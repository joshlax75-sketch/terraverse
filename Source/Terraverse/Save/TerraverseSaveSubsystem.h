// Copyright Terraverse. All Rights Reserved.

#pragma once

#include "CoreMinimal.h"
#include "Subsystems/GameInstanceSubsystem.h"
#include "TerraverseSaveSubsystem.generated.h"

class UTerraverseSaveGame;

DECLARE_DYNAMIC_MULTICAST_DELEGATE_OneParam(FTerraverseSaveCompleted, bool, bSuccess);
DECLARE_DYNAMIC_MULTICAST_DELEGATE_OneParam(FTerraverseLoadCompleted, bool, bSuccess);
DECLARE_DYNAMIC_MULTICAST_DELEGATE_OneParam(FTerraverseSaveActivity, bool, bIsSaving);

/**
 * All persistence goes through here.
 *
 * Two rules this class exists to enforce, both of which are console cert
 * requirements and both of which are easy to violate accidentally on PC:
 *
 *  1. Never touch the filesystem directly. Consoles do not give you a writable
 *     path -- saves go through a platform storage API that UGameplayStatics
 *     already abstracts. A stray IFileManager call works fine on Windows and
 *     fails cert.
 *
 *  2. Never block the game thread on a save. Writes are async, and while one is
 *     in flight the game must display a "saving" indicator and must not start a
 *     second write.
 */
UCLASS()
class TERRAVERSE_API UTerraverseSaveSubsystem : public UGameInstanceSubsystem
{
	GENERATED_BODY()

public:
	virtual void Initialize(FSubsystemCollectionBase& Collection) override;
	virtual void Deinitialize() override;

	/** Gathers current world state and writes it asynchronously. */
	UFUNCTION(BlueprintCallable, Category = "Terraverse|Save")
	void RequestSave();

	/** Reads the slot asynchronously and applies it once the world is ready. */
	UFUNCTION(BlueprintCallable, Category = "Terraverse|Save")
	void RequestLoad();

	UFUNCTION(BlueprintPure, Category = "Terraverse|Save")
	bool DoesSaveExist() const;

	UFUNCTION(BlueprintCallable, Category = "Terraverse|Save")
	void DeleteSave();

	/** True while a write is in flight. Bind the HUD's saving indicator to this. */
	UFUNCTION(BlueprintPure, Category = "Terraverse|Save")
	bool IsSaveInProgress() const { return bSaveInProgress; }

	UFUNCTION(BlueprintPure, Category = "Terraverse|Save")
	UTerraverseSaveGame* GetCurrentSave() const { return CurrentSave; }

	UPROPERTY(BlueprintAssignable, Category = "Terraverse|Save")
	FTerraverseSaveCompleted OnSaveCompleted;

	UPROPERTY(BlueprintAssignable, Category = "Terraverse|Save")
	FTerraverseLoadCompleted OnLoadCompleted;

	/** Drives the on-screen saving indicator; fires true on start, false on finish. */
	UPROPERTY(BlueprintAssignable, Category = "Terraverse|Save")
	FTerraverseSaveActivity OnSaveActivityChanged;

	/**
	 * Starts the autosave timer. Called by the game mode once play begins.
	 *
	 * This cannot happen in Initialize(): a game instance subsystem is created
	 * before any world exists, so there is no timer manager to register with
	 * yet and the timer would silently never fire.
	 */
	UFUNCTION(BlueprintCallable, Category = "Terraverse|Save")
	void StartAutosave();

	UFUNCTION(BlueprintCallable, Category = "Terraverse|Save")
	void StopAutosave();

	/** Called by gameplay to record a discovery without owning the save object. */
	void MarkPointOfInterestDiscovered(FName PointOfInterestId);

	bool IsPointOfInterestDiscovered(FName PointOfInterestId) const;

	/** Seconds between autosaves. Set to 0 to disable. */
	UPROPERTY(EditDefaultsOnly, Category = "Terraverse|Save")
	float AutosaveIntervalSeconds = 180.0f;

private:
	void HandleSaveCompleted(const FString& SlotName, int32 UserIndex, bool bSuccess);
	void HandleLoadCompleted(const FString& SlotName, int32 UserIndex, class USaveGame* LoadedGame);

	void GatherWorldState(UTerraverseSaveGame& OutSave) const;
	void ApplyWorldState(const UTerraverseSaveGame& InSave);

	void HandleAutosaveTimer();

	/**
	 * On console this must be the platform user index of the signed-in player
	 * who owns the save, not a hard-coded 0 -- otherwise player two's progress
	 * lands in player one's storage. Wire this to the local player's platform
	 * user id when you add profile support.
	 */
	int32 GetSaveUserIndex() const;

	UPROPERTY(Transient)
	TObjectPtr<UTerraverseSaveGame> CurrentSave;

	FTimerHandle AutosaveTimerHandle;

	bool bSaveInProgress = false;
	bool bLoadInProgress = false;

	/** Set when a save is requested while another is already writing. */
	bool bSavePendingAfterCurrent = false;
};
