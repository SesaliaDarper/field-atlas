# Windows 启动提示与发布签名

Field Atlas 1.7 使用 `asInvoker` 清单，以当前用户权限运行，启动不申请管理员权限。文件属性显示产品名与版本号；**文件属性里的公司名不是 Windows 验证过的发布者**。

- 未签名的下载可能出现“未知发布者”或 SmartScreen“Windows 已保护你的电脑”。当前构建没有配置信任的签名证书时仍保持未签名。不会改动安全设置、下载标记或证书信任存储。
- 有效的受信任 Authenticode 签名可标识证书主体并验证文件完整性。SmartScreen 仍可能根据应用信誉或设备策略提示；时间戳并不是免提示保证。防病毒报毒也需要单独分析，不应改用关闭防护。
- 仅通过已知发布渠道下载；校验下载包有助于确认内容和发布包相同，不能把哈希当成发布者签名。

便携包附带同名 `.sha256` 文件。下载后可在 PowerShell 里对照：

```powershell
Get-FileHash -Algorithm SHA256 .\TarkovLocator-Windows-v1.7.zip
Get-Content .\TarkovLocator-Windows-v1.7.zip.sha256
```

## 维护者：可选签名

准备受信任的代码签名证书、可供签名的私钥及 Windows SDK SignTool。以下流程只读取已安装证书的指纹，不导入证书，不读取或保存密码。为 CI 准备证书的工作应由维护者的密钥服务或受保护运行环境处理，不要把私钥放进 Git 或发布包。

```powershell
# 使用操作系统证书存储中的代码签名证书；有签名配置时自动签署 EXE。
powershell.exe -NoProfile -File .\build.ps1 -RequireSigning -SignThumbprint '<证书指纹>'

# 或为本次正式打包提供同样的签名配置。
$env:FIELD_ATLAS_SIGN_THUMBPRINT = '<证书指纹>'
powershell.exe -NoProfile -File .\package.ps1 -RequireSigning

# 也可单独签署构建好的 EXE，签署后再将它打入发布包。
powershell.exe -NoProfile -File .\tools\sign-release.ps1 -Path .\TarkovLocator.exe -Thumbprint '<证书指纹>'
```

默认从 `CurrentUser\My` 读取；证书在 `LocalMachine\My` 时设 `FIELD_ATLAS_SIGN_MACHINE_STORE=1`（单独签署也支持 `-MachineStore`）。可通过 `FIELD_ATLAS_SIGNTOOL_PATH` 指向已安装的 SignTool，或通过 `FIELD_ATLAS_TIMESTAMP_URL` 选择组织信任的 RFC 3161 时间戳服务。默认使用 DigiCert 时间戳端点；签名文件摘要、时间戳摘要都使用 SHA-256。证书选择用的 Windows 指纹不同于文件摘要。

签名在构建 EXE 后、打包前执行。缺失所选证书、时间戳失败或验证不通过会中止；不会将验证失败的签名写回原文件。可用 `Get-AuthenticodeSignature -LiteralPath .\TarkovLocator.exe` 确认状态为 `Valid` 且发布者符合预期；发布后也应对解压出的最终 EXE 复核。没有签名证书的本地开发构建不需要这些设置。
