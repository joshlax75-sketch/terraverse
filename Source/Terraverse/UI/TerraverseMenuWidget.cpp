// Copyright Terraverse. All Rights Reserved.

#include "UI/TerraverseMenuWidget.h"

#include "Components/Widget.h"
#include "Terraverse.h"
#include "Settings/TerraverseGameUserSettings.h"

UTerraverseMenuWidget::UTerraverseMenuWidget(const FObjectInitializer& ObjectInitializer)
	: Super(ObjectInitializer)
{
	// Without this the widget cannot hold focus at all, and gamepad navigation
	// silently does nothing. (UE 5.2 replaced the old bIsFocusable field with
	// this setter; on 5.0/5.1 assign bIsFocusable directly instead.)
	SetIsFocusable(true);
}

void UTerraverseMenuWidget::NativeConstruct()
{
	Super::NativeConstruct();

	if (const UTerraverseGameUserSettings* Settings = UTerraverseGameUserSettings::GetTerraverseSettings())
	{
		ApplySafeZonePadding(Settings->GetSafeZonePadding());
	}

	RestoreMenuFocus();
}

void UTerraverseMenuWidget::RestoreMenuFocus()
{
	if (InitialFocusWidget)
	{
		InitialFocusWidget->SetKeyboardFocus();
		return;
	}

	// Falling back to the menu root still lets the player back out with B/Circle
	// even if the Blueprint forgot to nominate a first control.
	SetKeyboardFocus();

	UE_LOG(LogTerraverse, Verbose,
		TEXT("%s has no InitialFocusWidget; gamepad navigation will start from the menu root."),
		*GetClass()->GetName());
}
