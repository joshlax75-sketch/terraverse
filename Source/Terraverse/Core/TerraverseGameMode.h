// Copyright Terraverse. All Rights Reserved.

#pragma once

#include "CoreMinimal.h"
#include "GameFramework/GameModeBase.h"
#include "TerraverseGameMode.generated.h"

/**
 * Single-player open world, so GameModeBase (not AGameMode) is the right base:
 * there is no match state to run and no reason to pay for the extra machinery.
 */
UCLASS(minimalapi)
class ATerraverseGameMode : public AGameModeBase
{
	GENERATED_BODY()

public:
	ATerraverseGameMode();

	virtual void StartPlay() override;

protected:
	/**
	 * Whether to restore the player's save on start. Off in PIE by default so
	 * that testing a specific spot in the world does not immediately teleport
	 * you back to wherever you last saved.
	 */
	UPROPERTY(EditDefaultsOnly, Category = "Terraverse")
	bool bLoadSaveOnStart = true;
};
