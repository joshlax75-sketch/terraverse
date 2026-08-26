// Copyright Terraverse. All Rights Reserved.

#include "Character/TerraversePlayerController.h"

#include "Blueprint/UserWidget.h"
#include "Engine/LocalPlayer.h"
#include "Kismet/GameplayStatics.h"
#include "Terraverse.h"
#include "Input/TerraverseInputDeviceSubsystem.h"
#include "UI/TerraverseMenuWidget.h"

ATerraversePlayerController::ATerraversePlayerController()
{
	bReplicates = false;
}

void ATerraversePlayerController::BeginPlay()
{
	Super::BeginPlay();

	if (HUDClass)
	{
		HUDWidget = CreateWidget<UUserWidget>(this, HUDClass);
		if (HUDWidget)
		{
			HUDWidget->AddToViewport(/*ZOrder=*/0);
		}
	}

	ApplyGameplayInputMode();
}

bool ATerraversePlayerController::InputKey(const FInputKeyEventArgs& Params)
{
	// Every key event tells us which physical device the player just used.
	// FKey::IsGamepadKey() is the authority here rather than the build platform,
	// because a PC player can pick up a pad at any moment and expects the button
	// prompts to follow them.
	//
	// Note: mouse *movement* arrives as an axis event, not a key event, so
	// nudging the mouse alone will not switch prompts back -- any click or key
	// press will. That trade keeps this hook off the per-frame axis path.
	if (const ULocalPlayer* LP = GetLocalPlayer())
	{
		if (UTerraverseInputDeviceSubsystem* DeviceSubsystem =
			LP->GetSubsystem<UTerraverseInputDeviceSubsystem>())
		{
			DeviceSubsystem->NotifyInputFromDevice(Params.Key.IsGamepadKey());
		}
	}

	return Super::InputKey(Params);
}

// ---------------------------------------------------------------------------
// Pause menu
// ---------------------------------------------------------------------------

bool ATerraversePlayerController::IsPauseMenuOpen() const
{
	return PauseMenu != nullptr && PauseMenu->IsInViewport();
}

void ATerraversePlayerController::TogglePauseMenu()
{
	if (IsPauseMenuOpen())
	{
		ClosePauseMenu();
	}
	else
	{
		OpenPauseMenu();
	}
}

void ATerraversePlayerController::OpenPauseMenu()
{
	if (IsPauseMenuOpen())
	{
		return;
	}

	if (!PauseMenuClass)
	{
		UE_LOG(LogTerraverse, Warning,
			TEXT("PauseMenuClass is not set on %s -- pause does nothing. Assign it on the controller Blueprint."),
			*GetName());
		return;
	}

	PauseMenu = CreateWidget<UTerraverseMenuWidget>(this, PauseMenuClass);
	if (!PauseMenu)
	{
		return;
	}

	PauseMenu->AddToViewport(/*ZOrder=*/10);
	SetPause(true);
	ApplyMenuInputMode(PauseMenu);
}

void ATerraversePlayerController::ClosePauseMenu()
{
	if (PauseMenu)
	{
		PauseMenu->RemoveFromParent();
		PauseMenu = nullptr;
	}

	SetPause(false);
	ApplyGameplayInputMode();
}

// ---------------------------------------------------------------------------
// Input modes
// ---------------------------------------------------------------------------

void ATerraversePlayerController::ApplyGameplayInputMode()
{
	FInputModeGameOnly Mode;
	Mode.SetConsumeCaptureMouseDown(true);
	SetInputMode(Mode);
	bShowMouseCursor = false;
}

void ATerraversePlayerController::ApplyMenuInputMode(UUserWidget* FocusTarget)
{
	FInputModeGameAndUI Mode;
	Mode.SetLockMouseToViewportBehavior(EMouseLockMode::DoNotLock);
	Mode.SetHideCursorDuringCapture(false);

	// Handing Slate an explicit focus target is what makes the menu navigable
	// with a d-pad. Without it the first stick press goes nowhere, which is an
	// outright cert failure on console: every menu must be fully operable with
	// the controller alone.
	if (FocusTarget)
	{
		Mode.SetWidgetToFocus(FocusTarget->TakeWidget());
	}

	SetInputMode(Mode);

	// Console has no cursor to show. On PC we show it so mouse users can click,
	// while the gamepad focus path above keeps working in parallel.
	bShowMouseCursor = PLATFORM_DESKTOP ? true : false;
}
