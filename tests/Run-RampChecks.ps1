param(
    [string]$AutoCADManagedDir = 'C:\Program Files\Autodesk\AutoCAD 2023',
    [switch]$Native
)

$ErrorActionPreference = 'Stop'
$taskRoot = Split-Path -Parent $PSScriptRoot
$outputDir = Join-Path $taskRoot 'artifacts\ramp-checks'
New-Item -ItemType Directory -Path $outputDir -Force | Out-Null

function Build-Checked([string]$project, [string[]]$extra = @()) {
    & dotnet build $project -c Release @extra
    if ($LASTEXITCODE -ne 0) { throw "Build failed: $project" }
}

Push-Location $taskRoot
try {
    Build-Checked 'StairDrawer.csproj' @("-p:AutoCADManagedDir=$AutoCADManagedDir", '-p:DeployAutoCADBundle=false')
    Build-Checked 'tests\StairDrawer.GeometryChecks\StairDrawer.GeometryChecks.csproj'
    & 'tests\StairDrawer.GeometryChecks\bin\Release\net48\StairDrawer.GeometryChecks.exe'
    if ($LASTEXITCODE -ne 0) { throw 'Geometry checks failed.' }
    Build-Checked 'tests\Preview\StairDrawer.PreviewChecks.csproj'
    & 'tests\Preview\bin\Release\net48\StairDrawer.PreviewChecks.exe' $outputDir
    if ($LASTEXITCODE -ne 0) { throw 'WPF preview checks failed.' }

    if ($Native) {
        Build-Checked 'tests\AutoCAD\StairDrawer.NativeChecks.csproj' @("-p:AutoCADManagedDir=$AutoCADManagedDir")
        $reportPath = Join-Path $outputDir 'native-report.txt'
        $scriptPath = Join-Path $outputDir 'native.scr'
        $testDll = (Join-Path $taskRoot 'tests\AutoCAD\bin\Release\net48\StairDrawer.NativeChecks.dll').Replace('\', '/')
        @('(setq rampOldSecure (getvar "SECURELOAD"))', '(setvar "SECURELOAD" 0)',
            '_.NETLOAD', ('"' + $testDll + '"'), 'RAMPNATIVECHECK', 'RAMPEXAMPLE',
            '(setvar "SECURELOAD" rampOldSecure)', '_.QUIT', '_Y', '') |
            Set-Content -LiteralPath $scriptPath -Encoding Ascii
        if (Test-Path -LiteralPath $reportPath) { Remove-Item -LiteralPath $reportPath }
        $savedEnvironment = @{}
        foreach ($name in @('STAIR_SHEET_PLUGIN_PATH', 'RAMP_CHECK_REPORT', 'RAMP_SAMPLE_DWG')) {
            $savedEnvironment[$name] = [Environment]::GetEnvironmentVariable($name, 'Process')
        }
        try {
            $env:STAIR_SHEET_PLUGIN_PATH = Join-Path $taskRoot 'bin\Release\net48\StairDrawer.dll'
            $env:RAMP_CHECK_REPORT = $reportPath
            $env:RAMP_SAMPLE_DWG = Join-Path $outputDir 'Ramp-QCVN-10-2024-sample.dwg'
            & (Join-Path $AutoCADManagedDir 'accoreconsole.exe') /s $scriptPath /l en-US *> (Join-Path $outputDir 'native-console.log')
            if (!(Test-Path -LiteralPath $reportPath) -or (Get-Content -LiteralPath $reportPath -Raw) -notmatch '^PASS:') {
                throw "AutoCAD checks failed; see $outputDir"
            }
            Get-Content -LiteralPath $reportPath
            if (!(Test-Path -LiteralPath $env:RAMP_SAMPLE_DWG)) { throw 'Sample DWG was not created.' }
        }
        finally {
            foreach ($name in $savedEnvironment.Keys) {
                [Environment]::SetEnvironmentVariable($name, $savedEnvironment[$name], 'Process')
            }
        }
    }
}
finally { Pop-Location }
