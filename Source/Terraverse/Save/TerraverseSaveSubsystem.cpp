// Copyright Terraverse. All Rights Reserved.

#include "Save/TerraverseSaveSubsystem.h"

#include "Engine/World.h"
#include "GameFramework/PlayerController.h"
#include "Kismet/GameplayStatics.h"
#include "TimerManager.h"
#include "Terraverse.h"
#include "Character/TerraverseCharacter.h"
#include "Save/TerraverseSaveGame.h"

namespace TerraverseSave
{
	/** Single-slot for the vertical slice. Multi-slot is a menu change, not an engine one. */
	static const FString SlotName = TEXT("TerraversePrimary");
}

void UTerraverseSaveSubsystem::Initialize(FSubsystemCollectionBase& Collection)
{
	Super::Initialize(Collection);

	CurrentSave = NewObject<UTerraverseSaveGame>(this);
}

void UTerraverseSaveSubsystem::Deinitialize()
{
	StopAutosave();

	OnSaveCompleted.Clear();
	OnLoadCompleted.Clear();
	OnSaveActivityChanged.Clear();

	Super::Deinitialize();
}

int32 UTerraverseSaveSubsystem::GetSaveUserIndex() const
{
	// Single-player, single-profile for now.
	return 0;
}

// ---------------------------------------------------------------------------
// Saving
// ---------------------------------------------------------------------------

void UTerraverseSaveSubsystem::RequestSave()
{
	if (!CurrentSave)
	{
		CurrentSave = NewObject<UTerraverseSaveGame>(this);
	}

	if (bSaveInProgress)
	{
		// Queue rather than drop: an autosave firing during a manual save should
		// still eventually land. Queue depth of one is enough -- coalescing
		// several pending saves into the latest world state is the correct
		// behaviour anyway.
		bSavePendingAfterCurrent = true;
		UE_LOG(LogTerraverse, Verbose, TEXT("Save already in progress; queued a follow-up save."));
		return;
	}

	GatherWorldState(*CurrentSave);

	bSaveInProgress = true;
	OnSaveActivityChanged.Broadcast(true);

	FAsyncSaveGameToSlotDelegate Delegate;
	Delegate.BindUObject(this, &UTerraverseSaveSubsystem::HandleSaveCompleted);

	UGameplayStatics::AsyncSaveGameToSlot(CurrentSave, TerraverseSave::SlotName, GetSaveUserIndex(), Delegate);
}

void UTerraverseSaveSubsystem::HandleSaveCompleted(const FString& SlotName, int32 UserIndex, const bool bSuccess)
{
	bSaveInProgress = false;
	OnSaveActivityChanged.Broadcast(false);

	if (bSuccess)
	{
		UE_LOG(LogTerraverse, Log, TEXT("Saved to slot '%s' (user %d)."), *SlotName, UserIndex);
	}
	else
	{
		// A failed write is player-visible on console -- storage full, or the
		// profile was signed out mid-write. Surface it rather than swallowing it.
		UE_LOG(LogTerraverse, Error, TEXT("Save to slot '%s' FAILED (user %d)."), *SlotName, UserIndex);
	}

	OnSaveCompleted.Broadcast(bSuccess);

	if (bSavePendingAfterCurrent)
	{
		bSavePendingAfterCurrent = false;
		RequestSave();
	}
}

void UTerraverseSaveSubsystem::GatherWorldState(UTerraverseSaveGame& OutSave) const
{
	const UWorld* World = GetWorld();
	if (!World)
	{
		return;
	}

	OutSave.SaveVersion = TERRAVERSE_SAVE_VERSION;
	OutSave.SavedAtUtc = FDateTime::UtcNow();
	OutSave.LevelName = World->GetMapName();

	if (const APlayerController* PC = World->GetFirstPlayerController())
	{
		if (const ATerraverseCharacter* Player = Cast<ATerraverseCharacter>(PC->GetPawn()))
		{
			// Store the control rotation's yaw rather than the mesh's, so the
			// player faces the same way the camera did when they saved.
			FTransform PlayerTransform = Player->GetActorTransform();
			PlayerTransform.SetRotation(FQuat(FRotator(0.0f, PC->GetControlRotation().Yaw, 0.0f)));
			OutSave.WorldState.PlayerTransform = PlayerTransform;
		}
	}

	// DiscoveredPointsOfInterest and PlaytimeSeconds are accumulated live on
	// CurrentSave, so they are already correct here.
}

// ---------------------------------------------------------------------------
// Loading
// ---------------------------------------------------------------------------

void UTerraverseSaveSubsystem::RequestLoad()
{
	if (bLoadInProgress)
	{
		return;
	}

	if (!DoesSaveExist())
	{
		UE_LOG(LogTerraverse, Log, TEXT("No save present in slot '%s'; starting fresh."), *TerraverseSave::SlotName);
		OnLoadCompleted.Broadcast(false);
		return;
	}

	bLoadInProgress = true;

	FAsyncLoadGameFromSlotDelegate Delegate;
	Delegate.BindUObject(this, &UTerraverseSaveSubsystem::HandleLoadCompleted);

	UGameplayStatics::AsyncLoadGameFromSlot(TerraverseSave::SlotName, GetSaveUserIndex(), Delegate);
}

void UTerraverseSaveSubsystem::HandleLoadCompleted(const FString& SlotName, int32 UserIndex, USaveGame* LoadedGame)
{
	bLoadInProgress = false;

	UTerraverseSaveGame* Loaded = Cast<UTerraverseSaveGame>(LoadedGame);
	if (!Loaded)
	{
		UE_LOG(LogTerraverse, Error, TEXT("Slot '%s' did not contain a Terraverse save."), *SlotName);
		OnLoadCompleted.Broadcast(false);
		return;
	}

	if (!Loaded->IsCompatible())
	{
		// Refuse rather than half-apply. A save written by a newer patch must
		// not be partially read by an older build.
		UE_LOG(LogTerraverse, Error,
			TEXT("Save in slot '%s' is version %d; this build supports up to %d. Refusing to load."),
			*SlotName, Loaded->SaveVersion, TERRAVERSE_SAVE_VERSION);
		OnLoadCompleted.Broadcast(false);
		return;
	}

	CurrentSave = Loaded;
	ApplyWorldState(*Loaded);

	UE_LOG(LogTerraverse, Log, TEXT("Loaded save from slot '%s' (user %d, saved %s UTC)."),
		*SlotName, UserIndex, *Loaded->SavedAtUtc.ToString());

	OnLoadCompleted.Broadcast(true);
}

void UTerraverseSaveSubsystem::ApplyWorldState(const UTerraverseSaveGame& InSave)
{
	UWorld* World = GetWorld();
	if (!World)
	{
		return;
	}

	if (const APlayerController* PC = World->GetFirstPlayerController())
	{
		if (ATerraverseCharacter* Player = Cast<ATerraverseCharacter>(PC->GetPawn()))
		{
			Player->ApplyRestoredTransform(InSave.WorldState.PlayerTransform);
		}
	}

	// World Partition streams cells around the player automatically once they
	// have been teleported, so there is nothing to restore for the terrain
	// itself -- only for actors whose state diverges from their placed defaults.
}

// ---------------------------------------------------------------------------
// Slot management
// ---------------------------------------------------------------------------

bool UTerraverseSaveSubsystem::DoesSaveExist() const
{
	return UGameplayStatics::DoesSaveGameExist(TerraverseSave::SlotName, GetSaveUserIndex());
}

void UTerraverseSaveSubsystem::DeleteSave()
{
	if (bSaveInProgress)
	{
		UE_LOG(LogTerraverse, Warning, TEXT("Refusing to delete a save while a write is in flight."));
		return;
	}

	UGameplayStatics::DeleteGameInSlot(TerraverseSave::SlotName, GetSaveUserIndex());
	CurrentSave = NewObject<UTerraverseSaveGame>(this);
}

// ---------------------------------------------------------------------------
// World state helpers
// ---------------------------------------------------------------------------

void UTerraverseSaveSubsystem::MarkPointOfInterestDiscovered(const FName PointOfInterestId)
{
	if (PointOfInterestId.IsNone() || !CurrentSave)
	{
		return;
	}

	bool bAlreadyPresent = false;
	CurrentSave->WorldState.DiscoveredPointsOfInterest.Add(PointOfInterestId, &bAlreadyPresent);

	if (!bAlreadyPresent)
	{
		UE_LOG(LogTerraverse, Log, TEXT("Discovered point of interest '%s'."), *PointOfInterestId.ToString());
	}
}

bool UTerraverseSaveSubsystem::IsPointOfInterestDiscovered(const FName PointOfInterestId) const
{
	return CurrentSave && CurrentSave->WorldState.DiscoveredPointsOfInterest.Contains(PointOfInterestId);
}

// ---------------------------------------------------------------------------
// Autosave
// ---------------------------------------------------------------------------

void UTerraverseSaveSubsystem::StartAutosave()
{
	UWorld* World = GetWorld();
	if (!World)
	{
		UE_LOG(LogTerraverse, Warning, TEXT("StartAutosave called with no world; autosave is disabled."));
		return;
	}

	if (AutosaveIntervalSeconds <= 0.0f)
	{
		UE_LOG(LogTerraverse, Log, TEXT("Autosave disabled (interval is %.1f)."), AutosaveIntervalSeconds);
		return;
	}

	World->GetTimerManager().SetTimer(
		AutosaveTimerHandle,
		FTimerDelegate::CreateUObject(this, &UTerraverseSaveSubsystem::HandleAutosaveTimer),
		AutosaveIntervalSeconds,
		/*bLoop=*/true);

	UE_LOG(LogTerraverse, Log, TEXT("Autosave every %.0f seconds."), AutosaveIntervalSeconds);
}

void UTerraverseSaveSubsystem::StopAutosave()
{
	if (const UWorld* World = GetWorld())
	{
		World->GetTimerManager().ClearTimer(AutosaveTimerHandle);
	}
}

void UTerraverseSaveSubsystem::HandleAutosaveTimer()
{
	const UWorld* World = GetWorld();
	if (!World || World->IsPaused())
	{
		// Autosaving behind the pause menu would write a state the player is
		// mid-way through changing in the settings screen.
		return;
	}

	RequestSave();
}
