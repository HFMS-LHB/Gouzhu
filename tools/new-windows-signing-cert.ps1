<#
.SYNOPSIS
    生成苟住（Gouzhu）Windows MSIX 10 年期长期自签名代码签名证书（CN=Gouzhu）。

.DESCRIPTION
    导出用于 GitHub Actions CI 签名的 GouzhuSigning.pfx（私钥）与用于新电脑首次信任的 Gouzhu.cer（公钥），
    并自动将 .pfx 转为单行 Base64 复制到剪贴板，便于直接粘贴到 GitHub Secret `WINDOWS_CERT_BASE64`。

    重要安全提示：
    - 切勿将生成的 .pfx 私钥文件提交到 Git 仓库！
    - 请妥善离线备份 .pfx 文件与密码；证书 CN=Gouzhu 必须与 Package.appxmanifest 的 Publisher 一致。

.EXAMPLE
    pwsh -File tools/new-windows-signing-cert.ps1
    （交互式输入强密码，避免密码留在命令历史中）

.EXAMPLE
    pwsh -File tools/new-windows-signing-cert.ps1 -OutDir "$HOME\Desktop\gouzhu-win-cert" -Years 10
#>
[CmdletBinding()]
param(
    [string]$Password,
    [string]$OutDir = (Join-Path $HOME 'Desktop\gouzhu-win-cert'),
    [ValidateRange(1, 30)]
    [int]$Years = 10
)

$ErrorActionPreference = 'Stop'

if ([string]::IsNullOrWhiteSpace($Password)) {
    $secPass = Read-Host -Prompt '请输入用于保护 .pfx 私钥的强密码' -AsSecureString
    $confirmPass = Read-Host -Prompt '请再次输入以确认密码' -AsSecureString

    $bstr1 = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($secPass)
    $bstr2 = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($confirmPass)
    try {
        $p1 = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($bstr1)
        $p2 = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($bstr2)
        if ([string]::IsNullOrWhiteSpace($p1)) {
            throw '密码不能为空。'
        }
        if ($p1 -cne $p2) {
            throw '两次输入的密码不一致，请重试。'
        }
    }
    finally {
        [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($bstr1)
        [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($bstr2)
    }
}
else {
    $secPass = ConvertTo-SecureString -String $Password -Force -AsPlainText
}

New-Item -ItemType Directory -Force -Path $OutDir | Out-Null

# 1. 生成 10 年期自签名代码签名证书（CN 必须与 Package.appxmanifest 中的 Publisher="CN=Gouzhu" 一致）
$cert = New-SelfSignedCertificate -Type Custom `
    -Subject 'CN=Gouzhu' `
    -KeyUsage DigitalSignature `
    -FriendlyName 'Gouzhu Code Signing' `
    -CertStoreLocation 'Cert:\CurrentUser\My' `
    -NotAfter (Get-Date).AddYears($Years) `
    -TextExtension @('2.5.29.37={text}1.3.6.1.5.5.7.3.3', '2.5.29.19={text}')

# 2. 导出 .pfx（私钥，用于 CI 签名）和 .cer（公钥，用于新电脑首次信任）
$pfxPath = Join-Path $OutDir 'GouzhuSigning.pfx'
$cerPath = Join-Path $OutDir 'Gouzhu.cer'
Export-PfxCertificate -Cert $cert -FilePath $pfxPath -Password $secPass | Out-Null
Export-Certificate -Cert $cert -FilePath $cerPath | Out-Null

# 3. 生成单行 Base64 并复制到剪贴板
$b64 = [Convert]::ToBase64String([IO.File]::ReadAllBytes($pfxPath))
Set-Clipboard -Value $b64

Write-Host ''
Write-Host "已生成 ${Years} 年期 Windows 代码签名证书：" -ForegroundColor Green
Write-Host "  Subject   : $($cert.Subject)"
Write-Host "  指纹      : $($cert.Thumbprint)"
Write-Host "  有效期至  : $($cert.NotAfter.ToString('yyyy-MM-dd'))"
Write-Host "  私钥文件  : $pfxPath"
Write-Host "  公钥文件  : $cerPath"
Write-Host ''
Write-Host '单行 Base64 已自动复制到剪贴板，请前往 GitHub 仓库 Settings → Secrets and variables → Actions 配置：' -ForegroundColor Cyan
Write-Host '  1. WINDOWS_CERT_BASE64   = （直接 Ctrl+V 粘贴剪贴板内容）'
Write-Host '  2. WINDOWS_CERT_PASSWORD = （刚才设置的私钥强密码）'
Write-Host ''
Write-Host '安全提醒：请离线妥善保管 GouzhuSigning.pfx 与密码，切勿提交到 Git 仓库。' -ForegroundColor Yellow
