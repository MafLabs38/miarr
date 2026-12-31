#!/bin/sh
# Build, tests and lint. The work is done only when this prints "CHECK OK".
# Usage: sh scripts/check.sh          (all)
#        sh scripts/check.sh back     (.NET only)
#        sh scripts/check.sh front    (React only)
set -e
cd "$(dirname "$0")/.."
PART="${1:-all}"
if [ "$PART" != "front" ]; then
  dotnet build tests/Miarr.Tests/Miarr.Tests.csproj -v quiet --nologo
  dotnet test --project tests/Miarr.Tests/Miarr.Tests.csproj --no-build
fi
if [ "$PART" != "back" ]; then
  [ -d node_modules ] || npm ci --no-audit --no-fund
  npm run -s typecheck
  npm run -s lint
  npm test
fi
echo "CHECK OK"
