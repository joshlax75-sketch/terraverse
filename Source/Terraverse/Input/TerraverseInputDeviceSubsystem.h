// Copyright Terraverse. All Rights Reserved.

#pragma once

#include "CoreMinimal.h"
#include "Subsystems/LocalPlayerSubsystem.h"
#include "TerraverseInputDeviceSubsystem.generated.h"

/** Which control scheme the player last actually touched. */
UENUM(BlueprintType)
enum class ETerraverseInputDevice : uint8
{
	KeyboardMouse,
	Gamepad
};

DECLARE_DYNAMIC_MULTICAST_DELEGATE_OneParam(FTerraverseInputDeviceChanged, ETerraverseInputDevice, NewDevice);

/**
 * Tracks whether the player is currently on gamepad or keyboard+mouse and
 * broadcasts when that flips.
 *
 * On PC this flips constantly -- players pick up a pad mid-session. On console
 * it is effectively pinned to Gamepad. Everything that draws a button prompt
 * should listen here rather than checking the platform, because "am I on
 * Windows" is not the same question as "is the player holding a controller".
 */
UCLASS()
class TERRAVERSE_API UTerraverseInputDeviceSubsystem : public ULocalPlayerSubsystem
{
	GENERATED_BODY()

public:
	virtual void Initialize(FSubsystemCollectionBase& Collection) override;
	virtual void Deinitialize() override;

	UFUNCTION(BlueprintPure, Category = "Terraverse|Input")
	ETerraverseInputDevice GetCurrentDevice() const { return CurrentDevice; }

	UFUNCTION(BlueprintPure, Category = "Terraverse|Input")
	bool IsUsingGamepad() const { return CurrentDevice == ETerraverseInputDevice::Gamepad; }

	/** Fires only on an actual change, not every frame. */
	UPROPERTY(BlueprintAssignable, Category = "Terraverse|Input")
	FTerraverseInputDeviceChanged OnInputDeviceChanged;

	/**
	 * Called by the player controller when it sees input arrive. Cheap enough to
	 * call per event; it early-outs unless the device actually changed.
	 */
	void NotifyInputFromDevice(bool bFromGamepad);

private:
	void SetCurrentDevice(ETerraverseInputDevice NewDevice);

	/**
	 * Console builds only ever see a pad, so we start there and let the first
	 * keyboard event on PC correct it. Starting on KBM instead would make every
	 * console build flash keyboard glyphs on the first frame.
	 */
	ETerraverseInputDevice CurrentDevice = ETerraverseInputDevice::Gamepad;

	bool bHasReceivedAnyInput = false;
};
