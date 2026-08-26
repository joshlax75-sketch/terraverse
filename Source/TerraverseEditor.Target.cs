// Copyright Terraverse. All Rights Reserved.

using UnrealBuildTool;
using System.Collections.Generic;

public class TerraverseEditorTarget : TargetRules
{
	public TerraverseEditorTarget(TargetInfo Target) : base(Target)
	{
		Type = TargetType.Editor;
		DefaultBuildSettings = BuildSettingsVersion.V5;
		IncludeOrderVersion = EngineIncludeOrderVersion.Unreal5_4;

		ExtraModuleNames.Add("Terraverse");
	}
}
