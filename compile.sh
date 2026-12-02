#!/bin/bash
# Needs the .NET 10 SDK. The csproj zips the build output (DLL + Assets + modinfo + icon) into an .scmod.
set -e
dotnet build UCM.csproj -c Release
cp bin/Release/UCM.scmod ./UCM.scmod
echo "Built ./UCM.scmod"
