#!/bin/sh
# Rebuilds the two libraries and copies them into the Unity game folder.
# Run this from the repository's top folder after changing SnookerPhysics or SnookerRules:
#     sh build-unity-plugins.sh
set -e
dotnet build -c Release SnookerRules
cp SnookerPhysics/bin/Release/netstandard2.1/SnookerPhysics.dll UnityGame/Assets/Snooker/Plugins/
cp SnookerRules/bin/Release/netstandard2.1/SnookerRules.dll UnityGame/Assets/Snooker/Plugins/
echo "Copied SnookerPhysics.dll and SnookerRules.dll into UnityGame/Assets/Snooker/Plugins"
