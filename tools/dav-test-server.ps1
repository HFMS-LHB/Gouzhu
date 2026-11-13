# 本地 WebDAV 测试服务器（仅用于验证备份客户端，支持 MKCOL / PUT / GET / PROPFIND / DELETE）
param(
    [int]$Port = 8089,
    [string]$Root = "$env:TEMP\ht-dav-test"
)

$null = New-Item -ItemType Directory -Force -Path $Root
$listener = New-Object System.Net.HttpListener
$listener.Prefixes.Add("http://127.0.0.1:$Port/")
$listener.Start()
Write-Host "WebDAV test server on http://127.0.0.1:$Port/ root=$Root"

while ($listener.IsListening) {
    try {
        $context = $listener.GetContext()
    } catch {
        break
    }

    $request = $context.Request
    $response = $context.Response
    $relative = $request.Url.AbsolutePath.TrimStart('/')
    $localPath = if ([string]::IsNullOrWhiteSpace($relative)) { $Root } else { Join-Path $Root $relative }

    Write-Host "$($request.HttpMethod) /$relative"

    try {
        switch ($request.HttpMethod) {
            'MKCOL' {
                if (-not (Test-Path $localPath)) { New-Item -ItemType Directory -Force -Path $localPath | Out-Null }
                $response.StatusCode = 201
            }
            'PUT' {
                $dir = Split-Path $localPath -Parent
                if (-not (Test-Path $dir)) { New-Item -ItemType Directory -Force -Path $dir | Out-Null }
                $stream = [System.IO.File]::Create($localPath)
                $request.InputStream.CopyTo($stream)
                $stream.Close()
                $response.StatusCode = 201
            }
            'GET' {
                if (Test-Path $localPath) {
                    $response.ContentType = 'application/octet-stream'
                    $bytes = [System.IO.File]::ReadAllBytes($localPath)
                    $response.OutputStream.Write($bytes, 0, $bytes.Length)
                } else {
                    $response.StatusCode = 404
                }
            }
            'DELETE' {
                if (Test-Path $localPath) { Remove-Item $localPath -Force }
                $response.StatusCode = 204
            }
            'PROPFIND' {
                $dir = if (Test-Path $localPath -PathType Container) { $localPath } else { Split-Path $localPath -Parent }
                $baseUrl = "http://127.0.0.1:$Port/"
                $items = @()

                if (Test-Path $dir) {
                    foreach ($file in Get-ChildItem $dir -File) {
                        $relativeFile = $file.FullName.Substring($Root.Length).TrimStart('\').Replace('\', '/')
                        $items += "<d:response><d:href>/$relativeFile</d:href><d:propstat><d:prop><d:getcontentlength>$($file.Length)</d:getcontentlength><d:getlastmodified>$($file.LastWriteTimeUtc.ToString('R'))</d:getlastmodified></d:prop><d:status>HTTP/1.1 200 OK</d:status></d:propstat></d:response>"
                    }
                }

                $xml = "<?xml version=`"1.0`" encoding=`"utf-8`"?><d:multistatus xmlns:d=`"DAV:`">$($items -join '')</d:multistatus>"
                $bytes = [System.Text.Encoding]::UTF8.GetBytes($xml)
                $response.ContentType = 'application/xml'
                $response.OutputStream.Write($bytes, 0, $bytes.Length)
            }
            default {
                $response.StatusCode = 405
            }
        }
    } catch {
        $response.StatusCode = 500
        Write-Host "ERR: $_"
    }

    $response.Close()
}
