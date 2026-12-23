#!/bin/sh
# Builds the DLL with mcs against KSP's own assemblies (a different mscorlib fails to load in KSP).
# Usage: MANAGED=<KSP>/KSP_x64_Data/Managed BDA=<KSP>/GameData/BDArmory/Plugins/BDArmory.dll ./build.sh
set -e
cd "$(dirname "$0")"
refs=""
for a in mscorlib System System.Core System.Xml Assembly-CSharp Assembly-CSharp-firstpass UnityEngine UnityEngine.CoreModule \
  UnityEngine.PhysicsModule UnityEngine.SharedInternalsModule UnityEngine.UI UnityEngine.UIModule UnityEngine.IMGUIModule UnityEngine.TextRenderingModule \
  UnityEngine.AnimationModule UnityEngine.InputLegacyModule KSPAssets; do refs="$refs -r:$MANAGED/$a.dll"; done
mcs -nologo -nostdlib -noconfig -target:library -optimize+ -out:GameData/BDArmoryProcPanels/Plugins/BDArmoryProcPanels.dll $refs -r:"$BDA" Source/*.cs
