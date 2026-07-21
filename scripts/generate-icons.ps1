[CmdletBinding()]
param()

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

Add-Type -AssemblyName System.Drawing

$repositoryRoot = [System.IO.Path]::GetFullPath(
    [System.IO.Path]::Combine($PSScriptRoot, ".."))
$assetDirectory = [System.IO.Path]::Combine(
    $repositoryRoot,
    "src",
    "ShotLume.App",
    "Assets")
$sizes = @(16, 20, 24, 32, 48, 64, 128, 256)

function Get-IconMetrics {
    param(
        [Parameter(Mandatory)]
        [int]$Size,
        [Parameter(Mandatory)]
        [bool]$Tray
    )

    $table = @{
        16  = @(2.0, 2.4, 4.8, 1.25)
        20  = @(2.25, 2.8, 6.0, 1.5)
        24  = @(2.5, 3.2, 7.2, 1.8)
        32  = @(3.5, 4.0, 9.5, 2.2)
        48  = @(5.0, 5.5, 14.0, 3.2)
        64  = @(6.5, 7.0, 18.5, 4.2)
        128 = @(13.0, 13.0, 37.0, 8.0)
        256 = @(26.0, 24.0, 74.0, 15.0)
    }
    $metrics = $table[$Size].Clone()
    if ($Tray -and $Size -le 24) {
        $metrics[1] = [double]$metrics[1] + 0.4
    }

    return $metrics
}

function New-IconPngBytes {
    param(
        [Parameter(Mandatory)]
        [int]$Size,
        [Parameter(Mandatory)]
        [System.Drawing.Color]$Color,
        [Parameter(Mandatory)]
        [bool]$Tray
    )

    $metrics = Get-IconMetrics -Size $Size -Tray $Tray
    $margin = [single]$metrics[0]
    $stroke = [single]$metrics[1]
    $arm = [single]$metrics[2]
    $dotRadius = [single]$metrics[3]
    $far = [single]($Size - $margin)
    $center = [single]($Size / 2.0)

    $bitmap = [System.Drawing.Bitmap]::new(
        $Size,
        $Size,
        [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    try {
        $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
        try {
            $graphics.Clear([System.Drawing.Color]::Transparent)
            $graphics.SmoothingMode =
                [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
            $graphics.PixelOffsetMode =
                [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
            $graphics.CompositingQuality =
                [System.Drawing.Drawing2D.CompositingQuality]::HighQuality

            $pen = [System.Drawing.Pen]::new($Color, $stroke)
            try {
                $pen.StartCap =
                    [System.Drawing.Drawing2D.LineCap]::Round
                $pen.EndCap =
                    [System.Drawing.Drawing2D.LineCap]::Round
                $pen.LineJoin =
                    [System.Drawing.Drawing2D.LineJoin]::Round

                $graphics.DrawLines(
                    $pen,
                    [System.Drawing.PointF[]]@(
                        [System.Drawing.PointF]::new($margin + $arm, $margin),
                        [System.Drawing.PointF]::new($margin, $margin),
                        [System.Drawing.PointF]::new($margin, $margin + $arm)))
                $graphics.DrawLines(
                    $pen,
                    [System.Drawing.PointF[]]@(
                        [System.Drawing.PointF]::new($far - $arm, $margin),
                        [System.Drawing.PointF]::new($far, $margin),
                        [System.Drawing.PointF]::new($far, $margin + $arm)))
                $graphics.DrawLines(
                    $pen,
                    [System.Drawing.PointF[]]@(
                        [System.Drawing.PointF]::new($margin, $far - $arm),
                        [System.Drawing.PointF]::new($margin, $far),
                        [System.Drawing.PointF]::new($margin + $arm, $far)))
                $graphics.DrawLines(
                    $pen,
                    [System.Drawing.PointF[]]@(
                        [System.Drawing.PointF]::new($far, $far - $arm),
                        [System.Drawing.PointF]::new($far, $far),
                        [System.Drawing.PointF]::new($far - $arm, $far)))
            }
            finally {
                $pen.Dispose()
            }

            $brush = [System.Drawing.SolidBrush]::new($Color)
            try {
                $graphics.FillEllipse(
                    $brush,
                    $center - $dotRadius,
                    $center - $dotRadius,
                    $dotRadius * 2,
                    $dotRadius * 2)
            }
            finally {
                $brush.Dispose()
            }
        }
        finally {
            $graphics.Dispose()
        }

        $stream = [System.IO.MemoryStream]::new()
        try {
            $bitmap.Save(
                $stream,
                [System.Drawing.Imaging.ImageFormat]::Png)
            return $stream.ToArray()
        }
        finally {
            $stream.Dispose()
        }
    }
    finally {
        $bitmap.Dispose()
    }
}

function Write-MultiSizeIcon {
    param(
        [Parameter(Mandatory)]
        [string]$Path,
        [Parameter(Mandatory)]
        [System.Drawing.Color]$Color,
        [Parameter(Mandatory)]
        [bool]$Tray
    )

    $images = foreach ($size in $sizes) {
        [pscustomobject]@{
            Size = $size
            Bytes = New-IconPngBytes -Size $size -Color $Color -Tray $Tray
        }
    }

    $stream = [System.IO.File]::Open(
        $Path,
        [System.IO.FileMode]::Create,
        [System.IO.FileAccess]::Write,
        [System.IO.FileShare]::None)
    try {
        $writer = [System.IO.BinaryWriter]::new($stream)
        try {
            $writer.Write([uint16]0)
            $writer.Write([uint16]1)
            $writer.Write([uint16]$images.Count)
            $offset = 6 + (16 * $images.Count)

            foreach ($image in $images) {
                $dimension = if ($image.Size -eq 256) {
                    [byte]0
                }
                else {
                    [byte]$image.Size
                }
                $writer.Write($dimension)
                $writer.Write($dimension)
                $writer.Write([byte]0)
                $writer.Write([byte]0)
                $writer.Write([uint16]1)
                $writer.Write([uint16]32)
                $writer.Write([uint32]$image.Bytes.Length)
                $writer.Write([uint32]$offset)
                $offset += $image.Bytes.Length
            }

            foreach ($image in $images) {
                $writer.Write([byte[]]$image.Bytes)
            }
        }
        finally {
            $writer.Dispose()
        }
    }
    finally {
        $stream.Dispose()
    }

    Write-Host "Generated $Path"
}

[System.IO.Directory]::CreateDirectory($assetDirectory) | Out-Null
Write-MultiSizeIcon `
    -Path ([System.IO.Path]::Combine($assetDirectory, "AppIcon.ico")) `
    -Color ([System.Drawing.ColorTranslator]::FromHtml("#1677FF")) `
    -Tray $false
Write-MultiSizeIcon `
    -Path ([System.IO.Path]::Combine($assetDirectory, "TrayIconLight.ico")) `
    -Color ([System.Drawing.Color]::White) `
    -Tray $true
Write-MultiSizeIcon `
    -Path ([System.IO.Path]::Combine($assetDirectory, "TrayIconDark.ico")) `
    -Color ([System.Drawing.ColorTranslator]::FromHtml("#202124")) `
    -Tray $true
