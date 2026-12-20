#!/usr/bin/env bash
set -euo pipefail

SCOPE="${1:-all}"
COVERAGE="${2:-}"
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
SETTINGS="$ROOT/coverlet.runsettings"
RESULTS="$ROOT/TestResults"

UNIT_PROJECTS=(
  "tests/HubManagement.Core.UnitTests/HubManagement.Core.UnitTests.csproj"
  "tests/HubManagement.Application.UnitTests/HubManagement.Application.UnitTests.csproj"
  "tests/HubManagement.Infrastructure.UnitTests/HubManagement.Infrastructure.UnitTests.csproj"
  "tests/HubManagement.Api.UnitTests/HubManagement.Api.UnitTests.csproj"
  "tests/HubManagement.Workers.UnitTests/HubManagement.Workers.UnitTests.csproj"
  "tests/SmartPackageHub.Common.UnitTests/SmartPackageHub.Common.UnitTests.csproj"
  "tests/SmartPackageHub.Domains.UnitTests/SmartPackageHub.Domains.UnitTests.csproj"
  "tests/SmartPackageHub.Applications.UnitTests/SmartPackageHub.Applications.UnitTests.csproj"
  "tests/SmartPackageHub.Infrastructures.UnitTests/SmartPackageHub.Infrastructures.UnitTests.csproj"
)

INTEGRATION_PROJECTS=(
  "tests/HubManagement.Infrastructure.IntegrationTests/HubManagement.Infrastructure.IntegrationTests.csproj"
  "tests/HubManagement.Api.IntegrationTests/HubManagement.Api.IntegrationTests.csproj"
)

run_project() {
  local project="$1"
  echo "Running $project"
  if [[ "$COVERAGE" == "coverage" ]]; then
    dotnet test "$ROOT/$project" --nologo --configuration Release --settings "$SETTINGS" --collect:"XPlat Code Coverage" --results-directory "$RESULTS"
  else
    dotnet test "$ROOT/$project" --nologo --configuration Release
  fi
}

if [[ "$SCOPE" == "unit" || "$SCOPE" == "all" ]]; then
  for project in "${UNIT_PROJECTS[@]}"; do
    run_project "$project"
  done
fi

if [[ "$SCOPE" == "integration" || "$SCOPE" == "all" ]]; then
  for project in "${INTEGRATION_PROJECTS[@]}"; do
    run_project "$project"
  done
fi

echo "Test scope '$SCOPE' completed."
