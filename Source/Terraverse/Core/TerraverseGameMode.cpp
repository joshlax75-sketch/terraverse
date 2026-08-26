// Copyright Terraverse. All Rights Reserved.

#include "Core/TerraverseGameMode.h"

#include "Engine/GameInstance.h"
#include "Engine/World.h"
#include "Terraverse.h"
#include "Character/TerraverseCharacter.h"
#include "Character/TerraversePlayerController.h"
#include "Save/TerraverseSaveSubsystem.h"
#include "Settings/TerraverseGameUserSettings.h"

ATerraverseGameMode::ATerraverseGameMode()
{
	// Defaults point at the C++ classes. Blueprint subclasses in
	// Content/Terraverse/Core override these -- that is where the mesh,
	// animation blueprint and input config get assigned.
	DefaultPawnClass = ATerraverseCharacter::StaticClass();
	PlayerControllerClass = ATerraversePlayerController::StaticClass();
}

void ATerraverseGameMode::StartPlay()
{
	Super::StartPlay();

	// First boot on any platform: pick a sane scalability baseline before the
	// player sees a frame, rather than shipping whatever the editor last used.
	if (UTerraverseGameUserSettings* Settings = UTerraverseGameUserSettings::GetTerraverseSettings())
	{
		if (Settings->GetLastConfirmedScreenResolution() == FIntPoint::ZeroValue)
		{
			Settings->ApplyPlatformDefaults();
		}
	}

	UGameInstance* GameInstance = GetGameInstance();
	UTerraverseSaveSubsystem* SaveSubsystem =
		GameInstance ? GameInstance->GetSubsystem<UTerraverseSaveSubsystem>() : nullptr;

	if (!SaveSubsystem)
	{
		return;
	}

	SaveSubsystem->StartAutosave();

	if (!bLoadSaveOnStart)
	{
		return;
	}

	// Restoring a save in PIE fights against iterating on a specific part of
	// the map: you drop into the level you wanted and are immediately
	// teleported back to wherever you last saved. Checked at runtime rather
	// than with #if WITH_EDITOR so that launching Standalone from the editor
	// still exercises the real load path.
	const UWorld* World = GetWorld();
	if (World && World->IsPlayInEditor())
	{
		UE_LOG(LogTerraverse, Log, TEXT("PIE session: skipping save restore."));
		return;
	}

	SaveSubsystem->RequestLoad();
}
