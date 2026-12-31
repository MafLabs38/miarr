#!/bin/sh
# Starts the application with a simulated Telegram, plays scripts/smoke.mjs, then stops it. Usage: sh scripts/recette.sh
cd "$(dirname "$0")/.."
export MIARR__TELEGRAM__MODE=Fake MIARR__LLM__BASEURL=fake MIARR__DATAFOLDER="$(mktemp -d)"
export ASPNETCORE_URLS=http://127.0.0.1:8586 MIARR_URL=http://127.0.0.1:8586
dotnet build src/Miarr/Miarr.csproj -v quiet --nologo || exit 1
dotnet src/Miarr/bin/Debug/net10.0/Miarr.dll > /tmp/miarr.log 2>&1 &
PID=$!
trap 'kill $PID 2>/dev/null' EXIT
node -e "const w=async()=>{for(let i=0;i<60;i++){try{if((await fetch(process.env.MIARR_URL+'/health/live')).ok)return}catch{}await new Promise(r=>setTimeout(r,500))}process.exit(1)};w()" || { tail -30 /tmp/miarr.log; exit 1; }
node scripts/smoke.mjs || { echo "--- application log"; tail -40 /tmp/miarr.log; exit 1; }
