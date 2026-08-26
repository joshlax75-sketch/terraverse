// Copyright Terraverse. All Rights Reserved.

#include "World/TerraversePointOfInterest.h"

#include "Components/SphereComponent.h"
#include "Components/StaticMeshComponent.h"
#include "Engine/World.h"
#include "GameFramework/Pawn.h"
#include "Terraverse.h"
#include "Platform/TerraversePlatformSubsystem.h"
#include "Save/TerraverseSaveSubsystem.h"

#if WITH_EDITOR
#include "Misc/MapErrors.h"
#include "Logging/MessageLog.h"
#include "Misc/UObjectToken.h"
#endif

ATerraversePointOfInterest::ATerraversePointOfInterest()
{
	PrimaryActorTick.bCanEverTick = false;

	SceneRoot = CreateDefaultSubobject<USceneComponent>(TEXT("SceneRoot"));
	SetRootComponent(SceneRoot);

	Mesh = CreateDefaultSubobject<UStaticMeshComponent>(TEXT("Mesh"));
	Mesh->SetupAttachment(SceneRoot);
	Mesh->SetCollisionEnabled(ECollisionEnabled::QueryAndPhysics);
	Mesh->SetCollisionResponseToAllChannels(ECR_Block);

	DiscoveryVolume = CreateDefaultSubobject<USphereComponent>(TEXT("DiscoveryVolume"));
	DiscoveryVolume->SetupAttachment(SceneRoot);
	DiscoveryVolume->SetSphereRadius(1500.0f);
	DiscoveryVolume->SetCollisionEnabled(ECollisionEnabled::QueryOnly);
	DiscoveryVolume->SetCollisionResponseToAllChannels(ECR_Ignore);
	DiscoveryVolume->SetCollisionResponseToChannel(ECC_Pawn, ECR_Overlap);
	DiscoveryVolume->SetGenerateOverlapEvents(true);

	InteractionPrompt = NSLOCTEXT("Terraverse", "PoiInteractPrompt", "Rest");
}

void ATerraversePointOfInterest::BeginPlay()
{
	Super::BeginPlay();

	DiscoveryVolume->OnComponentBeginOverlap.AddDynamic(this, &ATerraversePointOfInterest::HandleDiscoveryOverlap);

	// Restore discovery from the save so a previously found landmark does not
	// re-announce itself every time the streaming system reloads its cell.
	if (const UGameInstance* GameInstance = GetGameInstance())
	{
		if (const UTerraverseSaveSubsystem* SaveSubsystem = GameInstance->GetSubsystem<UTerraverseSaveSubsystem>())
		{
			bDiscovered = SaveSubsystem->IsPointOfInterestDiscovered(PointOfInterestId);
		}
	}
}

// ---------------------------------------------------------------------------
// Discovery
// ---------------------------------------------------------------------------

void ATerraversePointOfInterest::HandleDiscoveryOverlap(
	UPrimitiveComponent* /*OverlappedComponent*/,
	AActor* OtherActor,
	UPrimitiveComponent* /*OtherComp*/,
	int32 /*OtherBodyIndex*/,
	bool /*bFromSweep*/,
	const FHitResult& /*SweepResult*/)
{
	if (bDiscovered)
	{
		return;
	}

	APawn* Pawn = Cast<APawn>(OtherActor);
	if (!Pawn || !Pawn->IsPlayerControlled())
	{
		return;
	}

	MarkDiscovered(Pawn);
}

void ATerraversePointOfInterest::MarkDiscovered(APawn* DiscoveringPawn)
{
	bDiscovered = true;

	UGameInstance* GameInstance = GetGameInstance();
	if (!GameInstance)
	{
		return;
	}

	if (UTerraverseSaveSubsystem* SaveSubsystem = GameInstance->GetSubsystem<UTerraverseSaveSubsystem>())
	{
		SaveSubsystem->MarkPointOfInterestDiscovered(PointOfInterestId);
	}

	if (!DiscoveryAchievementId.IsNone())
	{
		if (UTerraversePlatformSubsystem* Platform = GameInstance->GetSubsystem<UTerraversePlatformSubsystem>())
		{
			Platform->UnlockAchievement(DiscoveryAchievementId);
		}
	}

	OnDiscovered.Broadcast(this);
}

// ---------------------------------------------------------------------------
// Interaction
// ---------------------------------------------------------------------------

FText ATerraversePointOfInterest::GetInteractionPrompt_Implementation() const
{
	return InteractionPrompt;
}

bool ATerraversePointOfInterest::CanInteract_Implementation(APawn* InstigatorPawn) const
{
	return InstigatorPawn != nullptr;
}

void ATerraversePointOfInterest::Interact_Implementation(APawn* InstigatorPawn)
{
	// Resting at a landmark is the natural save point in an open world: the
	// player chose to stop, so a write here never interrupts action.
	if (UGameInstance* GameInstance = GetGameInstance())
	{
		if (UTerraverseSaveSubsystem* SaveSubsystem = GameInstance->GetSubsystem<UTerraverseSaveSubsystem>())
		{
			SaveSubsystem->RequestSave();
		}
	}

	UE_LOG(LogTerraverse, Log, TEXT("Player rested at '%s'."), *DisplayName.ToString());
}

// ---------------------------------------------------------------------------
// Editor validation
// ---------------------------------------------------------------------------

#if WITH_EDITOR
void ATerraversePointOfInterest::CheckForErrors()
{
	Super::CheckForErrors();

	// A POI with no ID silently fails to persist, and that bug is invisible
	// until someone reloads a save hours later. Catch it in the map check
	// instead, which runs before cook.
	if (PointOfInterestId.IsNone())
	{
		FMessageLog("MapCheck").Warning()
			->AddToken(FUObjectToken::Create(this))
			->AddToken(FTextToken::Create(NSLOCTEXT("Terraverse", "PoiMissingId",
				"Point of interest has no PointOfInterestId; its discovery will not be saved.")));
	}
}
#endif
