// Copyright Terraverse. All Rights Reserved.

#pragma once

#include "CoreMinimal.h"
#include "GameFramework/Character.h"
#include "TerraverseCharacter.generated.h"

class UCameraComponent;
class USpringArmComponent;
class UTerraverseInputConfig;
struct FInputActionValue;

DECLARE_DYNAMIC_MULTICAST_DELEGATE_TwoParams(FTerraverseStaminaChanged, float, Current, float, Max);
DECLARE_DYNAMIC_MULTICAST_DELEGATE_OneParam(FTerraverseFocusChanged, AActor*, FocusedActor);

/**
 * The player character for the vertical slice: third person, gamepad-first,
 * sprint on a stamina budget, and a short interaction trace out of the camera.
 */
UCLASS(config = Game)
class TERRAVERSE_API ATerraverseCharacter : public ACharacter
{
	GENERATED_BODY()

public:
	ATerraverseCharacter();

	virtual void Tick(float DeltaSeconds) override;
	virtual void SetupPlayerInputComponent(class UInputComponent* PlayerInputComponent) override;
	virtual void PawnClientRestart() override;

	UFUNCTION(BlueprintPure, Category = "Terraverse|Movement")
	float GetStamina() const { return Stamina; }

	UFUNCTION(BlueprintPure, Category = "Terraverse|Movement")
	float GetMaxStamina() const { return MaxStamina; }

	UFUNCTION(BlueprintPure, Category = "Terraverse|Movement")
	bool IsSprinting() const { return bIsSprinting; }

	/** Actor currently under the interaction trace, or null. Drives the HUD prompt. */
	UFUNCTION(BlueprintPure, Category = "Terraverse|Interaction")
	AActor* GetFocusedInteractable() const { return FocusedInteractable.Get(); }

	UPROPERTY(BlueprintAssignable, Category = "Terraverse|Movement")
	FTerraverseStaminaChanged OnStaminaChanged;

	UPROPERTY(BlueprintAssignable, Category = "Terraverse|Interaction")
	FTerraverseFocusChanged OnFocusedInteractableChanged;

	/** Used by the save system to restore the player where they logged out. */
	void ApplyRestoredTransform(const FTransform& InTransform);

protected:
	// --- Input handlers -----------------------------------------------------
	void Input_Move(const FInputActionValue& Value);
	void Input_LookMouse(const FInputActionValue& Value);
	void Input_LookStick(const FInputActionValue& Value);
	void Input_SprintStart(const FInputActionValue& Value);
	void Input_SprintStop(const FInputActionValue& Value);
	void Input_Interact(const FInputActionValue& Value);
	void Input_Pause(const FInputActionValue& Value);

	// --- Components ---------------------------------------------------------
	UPROPERTY(VisibleAnywhere, BlueprintReadOnly, Category = "Camera", meta = (AllowPrivateAccess = "true"))
	TObjectPtr<USpringArmComponent> CameraBoom;

	UPROPERTY(VisibleAnywhere, BlueprintReadOnly, Category = "Camera", meta = (AllowPrivateAccess = "true"))
	TObjectPtr<UCameraComponent> FollowCamera;

	// --- Tuning -------------------------------------------------------------

	/** Assign the input config data asset on the Blueprint subclass. */
	UPROPERTY(EditDefaultsOnly, BlueprintReadOnly, Category = "Input")
	TObjectPtr<UTerraverseInputConfig> InputConfig;

	/**
	 * Degrees per second at full stick deflection. Mouse sensitivity is a
	 * separate multiplier in game settings because the two units are unrelated:
	 * this one is a rate, the mouse one scales a delta.
	 */
	UPROPERTY(EditDefaultsOnly, BlueprintReadWrite, Category = "Input", meta = (ClampMin = "10.0", ClampMax = "720.0"))
	float GamepadLookRateDegPerSec = 180.0f;

	/** Deadzone is handled by Enhanced Input modifiers; this only shapes response. */
	UPROPERTY(EditDefaultsOnly, BlueprintReadWrite, Category = "Input", meta = (ClampMin = "1.0", ClampMax = "4.0"))
	float GamepadLookExponent = 2.0f;

	UPROPERTY(EditDefaultsOnly, BlueprintReadWrite, Category = "Movement", meta = (ClampMin = "100.0"))
	float WalkSpeed = 450.0f;

	UPROPERTY(EditDefaultsOnly, BlueprintReadWrite, Category = "Movement", meta = (ClampMin = "100.0"))
	float SprintSpeed = 780.0f;

	UPROPERTY(EditDefaultsOnly, BlueprintReadWrite, Category = "Movement", meta = (ClampMin = "1.0"))
	float MaxStamina = 100.0f;

	UPROPERTY(EditDefaultsOnly, BlueprintReadWrite, Category = "Movement", meta = (ClampMin = "0.0"))
	float StaminaDrainPerSec = 18.0f;

	UPROPERTY(EditDefaultsOnly, BlueprintReadWrite, Category = "Movement", meta = (ClampMin = "0.0"))
	float StaminaRegenPerSec = 22.0f;

	/** Seconds after sprinting stops before stamina starts coming back. */
	UPROPERTY(EditDefaultsOnly, BlueprintReadWrite, Category = "Movement", meta = (ClampMin = "0.0"))
	float StaminaRegenDelay = 1.0f;

	UPROPERTY(EditDefaultsOnly, BlueprintReadWrite, Category = "Interaction", meta = (ClampMin = "50.0"))
	float InteractionRange = 350.0f;

	UPROPERTY(EditDefaultsOnly, BlueprintReadWrite, Category = "Interaction", meta = (ClampMin = "1.0"))
	float InteractionRadius = 40.0f;

	/**
	 * The interaction trace is not cheap enough to run every frame on a console
	 * CPU budget once there are NPCs and physics in the world, so it runs on an
	 * interval instead. 10Hz is well under the threshold where a player can
	 * notice the prompt appearing late.
	 */
	UPROPERTY(EditDefaultsOnly, BlueprintReadWrite, Category = "Interaction", meta = (ClampMin = "0.01"))
	float InteractionScanInterval = 0.1f;

private:
	void UpdateStamina(float DeltaSeconds);
	void ScanForInteractable();
	void SetFocusedInteractable(AActor* NewFocus);
	float ApplyLookCurve(float AxisValue) const;

	UPROPERTY(Transient)
	TWeakObjectPtr<AActor> FocusedInteractable;

	float Stamina = 0.0f;
	float TimeSinceSprintEnded = 0.0f;
	float TimeSinceInteractionScan = 0.0f;
	bool bIsSprinting = false;
	bool bWantsToSprint = false;
};
