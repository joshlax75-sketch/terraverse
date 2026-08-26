// Copyright Terraverse. All Rights Reserved.

#pragma once

#include "CoreMinimal.h"
#include "GameFramework/PlayerController.h"
#include "TerraversePlayerController.generated.h"

class UTerraverseMenuWidget;
class UUserWidget;

/**
 * Owns the two things that differ most between a PC build and a console build:
 * which control scheme is live, and how the pause menu takes focus.
 */
UCLASS()
class TERRAVERSE_API ATerraversePlayerController : public APlayerController
{
	GENERATED_BODY()

public:
	ATerraversePlayerController();

	virtual void BeginPlay() override;
	virtual bool InputKey(const FInputKeyEventArgs& Params) override;

	UFUNCTION(BlueprintCallable, Category = "Terraverse|UI")
	void TogglePauseMenu();

	UFUNCTION(BlueprintCallable, Category = "Terraverse|UI")
	void OpenPauseMenu();

	UFUNCTION(BlueprintCallable, Category = "Terraverse|UI")
	void ClosePauseMenu();

	UFUNCTION(BlueprintPure, Category = "Terraverse|UI")
	bool IsPauseMenuOpen() const;

protected:
	/** Set these on a Blueprint subclass of the controller. */
	UPROPERTY(EditDefaultsOnly, Category = "UI")
	TSubclassOf<UTerraverseMenuWidget> PauseMenuClass;

	UPROPERTY(EditDefaultsOnly, Category = "UI")
	TSubclassOf<UUserWidget> HUDClass;

private:
	void ApplyGameplayInputMode();
	void ApplyMenuInputMode(UUserWidget* FocusTarget);

	UPROPERTY(Transient)
	TObjectPtr<UTerraverseMenuWidget> PauseMenu;

	UPROPERTY(Transient)
	TObjectPtr<UUserWidget> HUDWidget;
};
