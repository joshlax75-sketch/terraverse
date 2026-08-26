// Copyright Terraverse. All Rights Reserved.

#pragma once

#include "CoreMinimal.h"
#include "Engine/DataAsset.h"
#include "TerraverseInputConfig.generated.h"

class UInputAction;
class UInputMappingContext;

/**
 * Every input action the player character understands, in one asset.
 *
 * Keeping these in a data asset (instead of hard-coded UPROPERTYs on the
 * character) means a designer can rebind the whole scheme without a recompile,
 * and it gives us one place to audit when a console TRC/XR check asks "can the
 * player remap controls?".
 */
UCLASS(BlueprintType, Const, meta = (DisplayName = "Terraverse Input Config"))
class TERRAVERSE_API UTerraverseInputConfig : public UDataAsset
{
	GENERATED_BODY()

public:
	/** Base mapping context applied while the player is in normal gameplay. */
	UPROPERTY(EditDefaultsOnly, BlueprintReadOnly, Category = "Contexts")
	TObjectPtr<UInputMappingContext> GameplayContext = nullptr;

	/** Priority for GameplayContext. Menus push a higher-priority context on top. */
	UPROPERTY(EditDefaultsOnly, BlueprintReadOnly, Category = "Contexts")
	int32 GameplayContextPriority = 0;

	/** 2D movement, Vector2D. Left stick / WASD. */
	UPROPERTY(EditDefaultsOnly, BlueprintReadOnly, Category = "Actions")
	TObjectPtr<UInputAction> MoveAction = nullptr;

	/**
	 * Look, mouse only. Mouse delta is already frame-independent, so this value
	 * is consumed raw. Bind this to Mouse XY 2D-Axis ONLY.
	 */
	UPROPERTY(EditDefaultsOnly, BlueprintReadOnly, Category = "Actions")
	TObjectPtr<UInputAction> LookMouseAction = nullptr;

	/**
	 * Look, gamepad only. A stick reports a sustained position, not a delta, so
	 * this value must be scaled by DeltaTime. Bind this to the right stick ONLY.
	 *
	 * Splitting mouse and stick look into two actions is the single most common
	 * thing PC-first projects get wrong when they first boot on a console: one
	 * shared action makes stick look framerate-dependent, so aiming feels
	 * different at 30fps and 60fps.
	 */
	UPROPERTY(EditDefaultsOnly, BlueprintReadOnly, Category = "Actions")
	TObjectPtr<UInputAction> LookStickAction = nullptr;

	UPROPERTY(EditDefaultsOnly, BlueprintReadOnly, Category = "Actions")
	TObjectPtr<UInputAction> JumpAction = nullptr;

	UPROPERTY(EditDefaultsOnly, BlueprintReadOnly, Category = "Actions")
	TObjectPtr<UInputAction> SprintAction = nullptr;

	UPROPERTY(EditDefaultsOnly, BlueprintReadOnly, Category = "Actions")
	TObjectPtr<UInputAction> InteractAction = nullptr;

	UPROPERTY(EditDefaultsOnly, BlueprintReadOnly, Category = "Actions")
	TObjectPtr<UInputAction> PauseAction = nullptr;
};
