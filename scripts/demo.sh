#!/bin/sh
# The interface on http://localhost:5173 with a simulated Telegram and model. Login code: 12345.
# Ctrl+C stops everything.
cd "$(dirname "$0")/.."
export MIARR__TELEGRAM__MODE=Fake MIARR__LLM__BASEURL=fake MIARR__DATAFOLDER="$PWD/.data"
export ASPNETCORE_URLS=http://127.0.0.1:8586
dotnet build src/Miarr/Miarr.csproj -v quiet --nologo || exit 1
dotnet src/Miarr/bin/Debug/net10.0/Miarr.dll &
PID=$!
trap 'kill $PID 2>/dev/null' EXIT INT
npm start
