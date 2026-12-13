param([Parameter(Mandatory=$true)][string]$ShareRoot,[string]$Destination="$env:LOCALAPPDATA\MW-Relay",[switch]$NoLaunch)
$ErrorActionPreference='Stop'
$root=(Resolve-Path -LiteralPath $ShareRoot).Path
$folder=Join-Path $root '.clipbridge'
New-Item -ItemType Directory -Force $folder,$Destination | Out-Null
$exe=Join-Path $Destination 'MW-Relay.exe'
$csc="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
& $csc /nologo /target:winexe "/win32icon:$PSScriptRoot\relay.ico" "/out:$exe" "$PSScriptRoot\Clip.cs"
if($LASTEXITCODE){throw 'Build failed. Quit MW Relay before installing.'}
[IO.File]::WriteAllText((Join-Path $Destination 'share.txt'),$root)
$ws=New-Object -ComObject WScript.Shell
foreach($name in 'Desktop','Programs','Startup'){
 $path=Join-Path ([Environment]::GetFolderPath($name)) 'MW Relay.lnk'
 $link=$ws.CreateShortcut($path)
 $link.TargetPath=$exe
 $link.WorkingDirectory=$Destination
 $link.IconLocation="$exe,0"
 $link.Description='MW Relay'
 $link.Arguments=if($name -eq 'Startup'){'--login'}else{''}
 $link.Save()
 if(!(Test-Path -LiteralPath $path)){throw "Shortcut missing: $path"}
}
if(!$NoLaunch){Start-Process -FilePath $exe}
