// Copyright Terraverse. All Rights Reserved.

#pragma once

#include "CoreMinimal.h"
#include "GameFramework/SaveGame.h"
#include "TerraverseSaveGame.generated.h"

/**
 * Bump this whenever the layout below changes in a way older saves cannot
 * satisfy. Shipping a patch that silently corrupts existing saves is one of the
 * fastest ways to fail recertification, so version from the very first commit.
 */
#define TERRAVERSE_SAVE_VERSION 1

USTRUCT(BlueprintType)
struct TERRAVERSE_API FTerraverseWorldState
{
	GENERATED_BODY()

	/** Where the player stood, including the yaw the camera was facing. */
	UPROPERTY(BlueprintReadWrite, Category = "Terraverse|Save")
	FTransform PlayerTransform = FTransform::Identity;

	/** Stable IDs of every point of interest the player has discovered. */
	UPROPERTY(BlueprintReadWrite, Category = "Terraverse|Save")
	TSet<FName> DiscoveredPointsOfInterest;

	/** Seconds of gameplay, excluding time spent paused. */
	UPROPERTY(BlueprintReadWrite, Category = "Terraverse|Save")
	float PlaytimeSeconds = 0.0f;
};

UCLASS(BlueprintType)
class TERRAVERSE_API UTerraverseSaveGame : public USaveGame
{
	GENERATED_BODY()

public:
	/** Compared against TERRAVERSE_SAVE_VERSION on load. */
	UPROPERTY(BlueprintReadWrite, Category = "Terraverse|Save")
	int32 SaveVersion = TERRAVERSE_SAVE_VERSION;

	/** Shown in the load menu without having to deserialise the whole world state. */
	UPROPERTY(BlueprintReadWrite, Category = "Terraverse|Save")
	FDateTime SavedAtUtc = FDateTime::MinValue();

	UPROPERTY(BlueprintReadWrite, Category = "Terraverse|Save")
	FString LevelName;

	UPROPERTY(BlueprintReadWrite, Category = "Terraverse|Save")
	FTerraverseWorldState WorldState;

	/**
	 * Returns false for saves this build cannot read. Migration for older but
	 * still-supported versions belongs here too, so there is exactly one place
	 * that decides what an old save means.
	 */
	bool IsCompatible() const
	{
		return SaveVersion > 0 && SaveVersion <= TERRAVERSE_SAVE_VERSION;
	}
};
