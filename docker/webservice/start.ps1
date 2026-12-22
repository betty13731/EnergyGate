param()

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$project = Join-Path $root 'src/apps/EnergyGate.WebService'
$settings = Get-Content (Join-Path $project 'appsettings.json') -Raw -Encoding UTF8 | ConvertFrom-Json
$mode = $settings.WebServiceLaunch.Mode

Push-Location $root
try {
    switch ($mode) {
        'Docker' {
            $localPath = Join-Path $root 'src/apps/Steampower.Settings/appsettings.Local.json'
            $savedVariables = @{}
            try {
                if (Test-Path -LiteralPath $localPath) {
                    $local = Get-Content -LiteralPath $localPath -Raw -Encoding UTF8 | ConvertFrom-Json
                    $values = @{
                        ENERGYGATE_DB_USER = $local.DbConnectionOptions.Development.User
                        ENERGYGATE_DB_PASSWORD = $local.DbConnectionOptions.Development.Password
                        ENERGYGATE_ARCHIVE_USER = $local.ArchiveDbOptions.Development.User
                        ENERGYGATE_ARCHIVE_PASSWORD = $local.ArchiveDbOptions.Development.Password
                    }
                    foreach ($name in $values.Keys) {
                        if ([string]::IsNullOrEmpty([Environment]::GetEnvironmentVariable($name, 'Process')) -and $values[$name]) {
                            $savedVariables[$name] = $null
                            [Environment]::SetEnvironmentVariable($name, $values[$name], 'Process')
                        }
                    }
                }
                docker compose -f docker/webservice/compose.yml up --build
                if ($LASTEXITCODE -ne 0) { throw "Docker Compose завершился с кодом $LASTEXITCODE." }
            }
            finally {
                foreach ($name in $savedVariables.Keys) {
                    [Environment]::SetEnvironmentVariable($name, $null, 'Process')
                }
            }
        }
        'Console' {
            $previousEnvironment = $env:ASPNETCORE_ENVIRONMENT
            $previousDevelopment = $env:AppOptions__Development
            try {
                $env:ASPNETCORE_ENVIRONMENT = 'Production'
                $env:AppOptions__Development = 'false'
                dotnet run --project $project --no-launch-profile --configuration Release
                if ($LASTEXITCODE -ne 0) { throw "WebService завершился с кодом $LASTEXITCODE." }
            }
            finally {
                $env:ASPNETCORE_ENVIRONMENT = $previousEnvironment
                $env:AppOptions__Development = $previousDevelopment
            }
        }
        default { throw "Неизвестный WebServiceLaunch:Mode '$mode'. Допустимы Docker и Console." }
    }
}
finally {
    Pop-Location
}
