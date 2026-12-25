param(
    [ValidateSet("unit", "integration", "all")]
    [string]$Scope = "all",
    [switch]$Coverage
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$settings = Join-Path $root "coverlet.runsettings"
$unitProjects = @(
    "tests\HubManagement.Core.UnitTests\HubManagement.Core.UnitTests.csproj",
    "tests\HubManagement.Application.UnitTests\HubManagement.Application.UnitTests.csproj",
    "tests\HubManagement.Infrastructure.UnitTests\HubManagement.Infrastructure.UnitTests.csproj",
    "tests\HubManagement.Api.UnitTests\HubManagement.Api.UnitTests.csproj",
    "tests\HubManagement.Workers.UnitTests\HubManagement.Workers.UnitTests.csproj",
    "tests\SmartPackageHub.Common.UnitTests\SmartPackageHub.Common.UnitTests.csproj",
    "tests\SmartPackageHub.Domains.UnitTests\SmartPackageHub.Domains.UnitTests.csproj",
    "tests\SmartPackageHub.Applications.UnitTests\SmartPackageHub.Applications.UnitTests.csproj",
    "tests\SmartPackageHub.Infrastructures.UnitTests\SmartPackageHub.Infrastructures.UnitTests.csproj"
)
$integrationProjects = @(
    "tests\HubManagement.Infrastructure.IntegrationTests\HubManagement.Infrastructure.IntegrationTests.csproj",
    "tests\HubManagement.Api.IntegrationTests\HubManagement.Api.IntegrationTests.csproj"
)

function Invoke-TestProject([string]$relativePath) {
    $project = Join-Path $root $relativePath
    $args = @("test", $project, "--nologo", "--configuration", "Release")
    if ($Coverage) {
        $args += @("--settings", $settings, "--collect:XPlat Code Coverage", "--results-directory", (Join-Path $root "TestResults"))
    }
    Write-Host "Running $relativePath"
    & dotnet @args
    if ($LASTEXITCODE -ne 0) {
        throw "Tests failed for $relativePath"
    }
}

if ($Scope -eq "unit" -or $Scope -eq "all") {
    foreach ($project in $unitProjects) { Invoke-TestProject $project }
}

if ($Scope -eq "integration" -or $Scope -eq "all") {
    foreach ($project in $integrationProjects) { Invoke-TestProject $project }
}

Write-Host "Test scope '$Scope' completed."
