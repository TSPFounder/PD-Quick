param([ValidateSet("Debug","Release")][string]$Configuration="Debug",[switch]$AppOnly)
$ErrorActionPreference="Stop"
$bundleRoot=$PSScriptRoot
$vswhere=Join-Path ${env:ProgramFiles(x86)} "Microsoft Visual Studio\Installer\vswhere.exe"
$msbuild=if(Test-Path -LiteralPath $vswhere){ & $vswhere -latest -products * -requires Microsoft.Component.MSBuild -find "MSBuild\**\Bin\MSBuild.exe" | Select-Object -First 1 }
if(!$msbuild){throw "Install Visual Studio Build Tools with MSBuild, .NET 10 SDK and Windows desktop build tools."}
$target=if($AppOnly){Join-Path $bundleRoot "PDQStudio\PDQStudio\PD Quick.csproj"}else{Join-Path $bundleRoot "PD Quick.sln"}
$localFeed=Join-Path $bundleRoot ".packages\feed"
[string[]]$sourceOptions=@()
if(Test-Path -LiteralPath $localFeed){$sourceOptions=@("/p:RestoreSources=$localFeed")}
& $msbuild $target @sourceOptions /m /nr:false /restore /t:Build "/p:Configuration=$Configuration" "/p:RestoreConfigFile=$bundleRoot\NuGet.Config" "/p:RestorePackagesPath=$bundleRoot\.packages\restored" /p:NuGetAudit=false /verbosity:minimal
if($LASTEXITCODE -ne 0){exit $LASTEXITCODE}
