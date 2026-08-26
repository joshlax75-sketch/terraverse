// Copyright Terraverse. All Rights Reserved.

#include "Platform/TerraversePlatformSubsystem.h"

#include "Terraverse.h"

void UTerraversePlatformSubsystem::Initialize(FSubsystemCollectionBase& Collection)
{
	Super::Initialize(Collection);

	UE_LOG(LogTerraverse, Log, TEXT("Platform subsystem online: %s"), *GetPlatformDisplayName());
}

void UTerraversePlatformSubsystem::UnlockAchievement(const FName AchievementId)
{
	if (AchievementId.IsNone() || UnlockedThisSession.Contains(AchievementId))
	{
		return;
	}

	UnlockedThisSession.Add(AchievementId);

	// --- Platform hook ------------------------------------------------------
	// Replace this log with the platform write. The shape is the same on every
	// platform: an async call that can fail (offline, signed out) and must not
	// block the game thread or pop its own error dialog on failure.
	//
	//   Xbox (GDK):        XblAchievementsUpdateAchievementAsync
	//   PlayStation:       sceNpTrophyUnlockTrophy
	//   Steam:             SetAchievement + StoreStats
	//
	// In Unreal, the portable route is the Online Subsystem's achievement
	// interface, which each platform's OSS plugin implements -- that keeps this
	// function to one call instead of three #if branches.
	UE_LOG(LogTerraverse, Log, TEXT("[Achievement] Unlocked '%s' (no platform backend bound in this build)."),
		*AchievementId.ToString());

	OnAchievementUnlocked.Broadcast(AchievementId);
}

bool UTerraversePlatformSubsystem::IsAchievementUnlocked(const FName AchievementId) const
{
	return UnlockedThisSession.Contains(AchievementId);
}

FString UTerraversePlatformSubsystem::GetPlatformDisplayName() const
{
	return FString(FPlatformProperties::PlatformName());
}

bool UTerraversePlatformSubsystem::RequiresUserSignIn() const
{
	// Consoles gate play behind a signed-in profile and require the game to
	// handle that profile being signed out mid-session. Desktop does not.
	return !PLATFORM_DESKTOP;
}
