# SPDX-License-Identifier: GPL-3.0-only
param([switch]$Test)
$ErrorActionPreference = 'Stop'
Push-Location -LiteralPath $PSScriptRoot
try {
    $fx = "$env:windir\Microsoft.NET\Framework64\v4.0.30319"
    $win = "$env:windir\System32\WinMetadata"
    $refs = @("System.IO.Compression.dll","System.IO.Compression.FileSystem.dll","System.Security.dll","System.Drawing.dll","$win\Windows.Media.winmd","$win\Windows.Graphics.winmd","$win\Windows.UI.winmd","System.Web.Extensions.dll","System.Windows.Forms.dll","$fx\System.Xaml.dll","$fx\WPF\PresentationFramework.dll","$fx\WPF\PresentationCore.dll","$fx\WPF\WindowsBase.dll","$fx\System.Runtime.InteropServices.WindowsRuntime.dll","$fx\System.Runtime.dll","$fx\System.Collections.dll","$fx\System.Threading.Tasks.dll","$fx\System.IO.dll","$win\Windows.Foundation.winmd","$win\Windows.Storage.winmd","$win\Windows.Devices.winmd")
    $opts = @('/nologo','/platform:x64','/optimize+','/codepage:65001','/resource:Styles.xaml,Styles.xaml','/resource:Hero.xaml,Hero.xaml','/resource:Telefono.html,Telefono.html')
    foreach ($file in $refs){ $opts += "/r:$file" }
    if ($Test) {
        & "$fx\csc.exe" @opts /target:exe /main:Vela.Tests /out:TestVela.exe /define:TEST *.cs
    } else {
        & "$fx\csc.exe" @opts /target:winexe /main:Vela.Program /out:VelaPro.exe /win32manifest:Vela.manifest /win32icon:Vela.ico *.cs
    }
    if ($LASTEXITCODE -ne 0) {throw "Compilazione non riuscita"}
} finally { Pop-Location }
