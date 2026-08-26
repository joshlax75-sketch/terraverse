// Copyright Terraverse. All Rights Reserved.

#pragma once

#include "CoreMinimal.h"
#include "Subsystems/GameInstanceSubsystem.h"
#include "TerraversePlatformSubsystem.generated.h"

DECLARE_DYNAMIC_MULTICAST_DELEGATE_OneParam(FTerraverseAchievementUnlocked, FName, AchievementId);

/**
 * The seam between gameplay code and whichever platform the build is running
 * on: achievements on Xbox, trophies on PlayStation, Steam/EGS/nothing on PC.
 *
 * Gameplay only ever calls UnlockAchievement("SomeId"). It never learns which
 * platform it is on, which is the point -- the moment an "#if XBOX" appears in
 * a gameplay file, every future platform costs another pass over that file.
 *
 * IMPORTANT: the console implementations cannot live in this repository. Both
 * Microsoft's GDK and Sony's SDK are distributed under NDA to approved
 * developers only, and their headers must never be committed to a public repo.
 * The real implementations go in Platforms/<Platform>/, which .gitignore
 * excludes. See docs/CONSOLE_PATH.md for how that directory is structured and
 * how you get access to it in the first place.
 */
UCLASS()
class TERRAVERSE_API UTerraversePlatformSubsystem : public UGameInstanceSubsystem
{
	GENERATED_BODY()

public:
	virtual void Initialize(FSubsystemCollectionBase& Collection) override;

	/**
	 * Unlocks by our own stable ID, not the platform's. Each platform assigns
	 * its own achievement identifiers during store setup, and mapping them here
	 * means gameplay code never has to care that Xbox calls it "ACH_01" and
	 * PlayStation calls it trophy index 4.
	 */
	UFUNCTION(BlueprintCallable, Category = "Terraverse|Platform")
	void UnlockAchievement(FName AchievementId);

	UFUNCTION(BlueprintPure, Category = "Terraverse|Platform")
	bool IsAchievementUnlocked(FName AchievementId) const;

	/**
	 * Human-readable name of the running platform, for debug overlays and bug
	 * reports. Never branch gameplay on this.
	 */
	UFUNCTION(BlueprintPure, Category = "Terraverse|Platform")
	FString GetPlatformDisplayName() const;

	/** True where the OS owns the "press any button to sign in" flow. */
	UFUNCTION(BlueprintPure, Category = "Terraverse|Platform")
	bool RequiresUserSignIn() const;

	UPROPERTY(BlueprintAssignable, Category = "Terraverse|Platform")
	FTerraverseAchievementUnlocked OnAchievementUnlocked;

private:
	/**
	 * Local mirror so repeat unlocks do not spam the platform service. The
	 * platform is still the source of truth across sessions -- this only
	 * de-duplicates within one run.
	 */
	UPROPERTY(Transient)
	TSet<FName> UnlockedThisSession;
};
