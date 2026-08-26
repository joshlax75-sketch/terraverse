// Copyright Terraverse. All Rights Reserved.

#pragma once

#include "CoreMinimal.h"
#include "UObject/Interface.h"
#include "TerraverseInteractable.generated.h"

class APawn;

UINTERFACE(MinimalAPI, BlueprintType, meta = (CannotImplementInterfaceInBlueprint = false))
class UTerraverseInteractable : public UInterface
{
	GENERATED_BODY()
};

/**
 * Anything the player can walk up to and press Interact on.
 *
 * Implemented in C++ (doors, POIs) and in Blueprint (one-off set pieces), which
 * is why every entry point is a BlueprintNativeEvent.
 */
class TERRAVERSE_API ITerraverseInteractable
{
	GENERATED_BODY()

public:
	/**
	 * Short verb shown in the prompt, e.g. "Open" or "Rest". Keep it under ~16
	 * characters -- console safe-area margins eat long strings, and this string
	 * has to survive localisation into German without wrapping.
	 */
	UFUNCTION(BlueprintNativeEvent, BlueprintCallable, Category = "Terraverse|Interaction")
	FText GetInteractionPrompt() const;

	/** Return false to be skipped by the interaction trace (already looted, locked, etc). */
	UFUNCTION(BlueprintNativeEvent, BlueprintCallable, Category = "Terraverse|Interaction")
	bool CanInteract(APawn* InstigatorPawn) const;

	UFUNCTION(BlueprintNativeEvent, BlueprintCallable, Category = "Terraverse|Interaction")
	void Interact(APawn* InstigatorPawn);
};
