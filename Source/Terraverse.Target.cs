// Copyright Terraverse. All Rights Reserved.

using UnrealBuildTool;
using System.Collections.Generic;

public class TerraverseTarget : TargetRules
{
	public TerraverseTarget(TargetInfo Target) : base(Target)
	{
		Type = TargetType.Game;
		DefaultBuildSettings = BuildSettingsVersion.V5;
		IncludeOrderVersion = EngineIncludeOrderVersion.Unreal5_4;

		ExtraModuleNames.Add("Terraverse");

		// Console targets require these to be off in shipping builds anyway; being
		// explicit here keeps PC shipping builds honest about what console cert
		// will actually run.
		if (Target.Configuration == UnrealTargetConfiguration.Shipping)
		{
			bUseLoggingInShipping = false;
			bUseChecksInShipping = false;
		}
	}
}
