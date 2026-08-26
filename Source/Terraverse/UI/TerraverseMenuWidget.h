// Copyright Terraverse. All Rights Reserved.

#pragma once

#include "CoreMinimal.h"
#include "Blueprint/UserWidget.h"
#include "TerraverseMenuWidget.generated.h"

class UWidget;

/**
 * Base class for every full-screen menu.
 *
 * It exists to make one guarantee that is easy to forget on a mouse-driven PC
 * and impossible to ship without on console: when this menu opens, something is
 * focused, and the player can reach every control from the d-pad alone.
 */
UCLASS(Abstract)
class TERRAVERSE_API UTerraverseMenuWidget : public UUserWidget
{
	GENERATED_BODY()

public:
	UTerraverseMenuWidget(const FObjectInitializer& ObjectInitializer);

	virtual void NativeConstruct() override;

	/** Focus this on open. Set it to the first button in the Blueprint's designer. */
	UPROPERTY(BlueprintReadWrite, Category = "Terraverse|UI", meta = (BindWidgetOptional))
	TObjectPtr<UWidget> InitialFocusWidget;

	/**
	 * Re-applies focus. Call after rebuilding a list, because destroying the
	 * focused widget drops focus to nothing and strands a gamepad player with a
	 * menu they cannot move around in.
	 */
	UFUNCTION(BlueprintCallable, Category = "Terraverse|UI")
	void RestoreMenuFocus();

	/**
	 * Applies the player's safe-zone setting as padding on this menu's root.
	 * Called on construct; call again if the setting changes while open.
	 */
	UFUNCTION(BlueprintImplementableEvent, Category = "Terraverse|UI")
	void ApplySafeZonePadding(float PaddingFraction);
};
