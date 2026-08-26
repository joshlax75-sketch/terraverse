// Copyright Terraverse. All Rights Reserved.

#include "World/TerraverseInteractable.h"

FText ITerraverseInteractable::GetInteractionPrompt_Implementation() const
{
	return NSLOCTEXT("Terraverse", "DefaultInteractPrompt", "Interact");
}

bool ITerraverseInteractable::CanInteract_Implementation(APawn* InstigatorPawn) const
{
	return InstigatorPawn != nullptr;
}

void ITerraverseInteractable::Interact_Implementation(APawn* InstigatorPawn)
{
	// Deliberately empty -- implementers supply the behaviour.
}
