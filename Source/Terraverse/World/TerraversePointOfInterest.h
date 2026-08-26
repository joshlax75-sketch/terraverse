// Copyright Terraverse. All Rights Reserved.

#pragma once

#include "CoreMinimal.h"
#include "GameFramework/Actor.h"
#include "World/TerraverseInteractable.h"
#include "TerraversePointOfInterest.generated.h"

class ATerraversePointOfInterest;
class USphereComponent;
class UStaticMeshComponent;

DECLARE_DYNAMIC_MULTICAST_DELEGATE_OneParam(FTerraversePoiDiscovered, ATerraversePointOfInterest*, PointOfInterest);

/**
 * A landmark the player can find and rest at: the smallest unit of "there is
 * something out there" that makes an open world worth traversing.
 *
 * Discovery is proximity-based (walk near it) and separate from interaction
 * (press the button to use it), because those are two different beats.
 */
UCLASS(Blueprintable)
class TERRAVERSE_API ATerraversePointOfInterest : public AActor, public ITerraverseInteractable
{
	GENERATED_BODY()

public:
	ATerraversePointOfInterest();

	virtual void BeginPlay() override;

	// --- ITerraverseInteractable -------------------------------------------
	virtual FText GetInteractionPrompt_Implementation() const override;
	virtual bool CanInteract_Implementation(APawn* InstigatorPawn) const override;
	virtual void Interact_Implementation(APawn* InstigatorPawn) override;

	UFUNCTION(BlueprintPure, Category = "Terraverse|World")
	FName GetPointOfInterestId() const { return PointOfInterestId; }

	UFUNCTION(BlueprintPure, Category = "Terraverse|World")
	bool IsDiscovered() const { return bDiscovered; }

	UPROPERTY(BlueprintAssignable, Category = "Terraverse|World")
	FTerraversePoiDiscovered OnDiscovered;

protected:
	/**
	 * Stable identity used by the save file. It must never change once a build
	 * has shipped, which is why it is authored by hand rather than derived from
	 * the actor name -- renaming an actor in the editor would orphan every
	 * existing save's discovery record.
	 */
	UPROPERTY(EditInstanceOnly, BlueprintReadOnly, Category = "Terraverse|World")
	FName PointOfInterestId;

	UPROPERTY(EditAnywhere, BlueprintReadOnly, Category = "Terraverse|World")
	FText DisplayName;

	UPROPERTY(EditAnywhere, BlueprintReadOnly, Category = "Terraverse|World")
	FText InteractionPrompt;

	/** Achievement/trophy unlocked on first discovery. Leave empty for none. */
	UPROPERTY(EditAnywhere, BlueprintReadOnly, Category = "Terraverse|World")
	FName DiscoveryAchievementId;

	UPROPERTY(VisibleAnywhere, BlueprintReadOnly, Category = "Components")
	TObjectPtr<USceneComponent> SceneRoot;

	UPROPERTY(VisibleAnywhere, BlueprintReadOnly, Category = "Components")
	TObjectPtr<UStaticMeshComponent> Mesh;

	/** Walking inside this marks the POI discovered. */
	UPROPERTY(VisibleAnywhere, BlueprintReadOnly, Category = "Components")
	TObjectPtr<USphereComponent> DiscoveryVolume;

	UFUNCTION()
	void HandleDiscoveryOverlap(
		UPrimitiveComponent* OverlappedComponent,
		AActor* OtherActor,
		UPrimitiveComponent* OtherComp,
		int32 OtherBodyIndex,
		bool bFromSweep,
		const FHitResult& SweepResult);

#if WITH_EDITOR
	virtual void CheckForErrors() override;
#endif

private:
	void MarkDiscovered(APawn* DiscoveringPawn);

	bool bDiscovered = false;
};
