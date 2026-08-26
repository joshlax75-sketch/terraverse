// Copyright Terraverse. All Rights Reserved.

#include "Character/TerraverseCharacter.h"

#include "Camera/CameraComponent.h"
#include "Components/CapsuleComponent.h"
#include "EnhancedInputComponent.h"
#include "EnhancedInputSubsystems.h"
#include "GameFramework/CharacterMovementComponent.h"
#include "GameFramework/SpringArmComponent.h"
#include "Engine/World.h"
#include "InputActionValue.h"
#include "Terraverse.h"
#include "Character/TerraversePlayerController.h"
#include "Input/TerraverseInputConfig.h"
#include "Settings/TerraverseGameUserSettings.h"
#include "World/TerraverseInteractable.h"

ATerraverseCharacter::ATerraverseCharacter()
{
	PrimaryActorTick.bCanEverTick = true;

	GetCapsuleComponent()->InitCapsuleSize(42.0f, 96.0f);

	// Third-person "the character faces where they run" scheme. The controller
	// owns pitch/yaw for the camera; the mesh turns to follow velocity.
	bUseControllerRotationPitch = false;
	bUseControllerRotationYaw = false;
	bUseControllerRotationRoll = false;

	UCharacterMovementComponent* Movement = GetCharacterMovement();
	Movement->bOrientRotationToMovement = true;
	Movement->RotationRate = FRotator(0.0f, 540.0f, 0.0f);
	Movement->JumpZVelocity = 620.0f;
	Movement->AirControl = 0.30f;
	Movement->MaxWalkSpeed = WalkSpeed;
	Movement->MinAnalogWalkSpeed = 20.0f;
	Movement->BrakingDecelerationWalking = 2000.0f;
	// Traversing a large streamed world means walking off ledges constantly;
	// this keeps the character from snagging on cell-boundary geometry seams.
	Movement->bUseFlatBaseForFloorChecks = true;

	CameraBoom = CreateDefaultSubobject<USpringArmComponent>(TEXT("CameraBoom"));
	CameraBoom->SetupAttachment(RootComponent);
	CameraBoom->TargetArmLength = 400.0f;
	CameraBoom->bUsePawnControlRotation = true;
	CameraBoom->SocketOffset = FVector(0.0f, 60.0f, 60.0f);
	// Probe so the camera pulls in rather than clipping through world geometry.
	CameraBoom->bDoCollisionTest = true;
	CameraBoom->ProbeSize = 12.0f;

	FollowCamera = CreateDefaultSubobject<UCameraComponent>(TEXT("FollowCamera"));
	FollowCamera->SetupAttachment(CameraBoom, USpringArmComponent::SocketName);
	FollowCamera->bUsePawnControlRotation = false;

	Stamina = MaxStamina;
}

void ATerraverseCharacter::PawnClientRestart()
{
	Super::PawnClientRestart();

	// Push the gameplay mapping context. This has to happen on restart rather
	// than BeginPlay: respawns and seamless travel re-run this path, and a
	// context registered in BeginPlay would be silently lost.
	if (const APlayerController* PC = Cast<APlayerController>(GetController()))
	{
		if (UEnhancedInputLocalPlayerSubsystem* Subsystem =
			ULocalPlayer::GetSubsystem<UEnhancedInputLocalPlayerSubsystem>(PC->GetLocalPlayer()))
		{
			Subsystem->ClearAllMappings();

			if (InputConfig && InputConfig->GameplayContext)
			{
				Subsystem->AddMappingContext(InputConfig->GameplayContext, InputConfig->GameplayContextPriority);
			}
			else
			{
				UE_LOG(LogTerraverse, Error,
					TEXT("%s has no InputConfig/GameplayContext assigned -- the player will not be able to move. "
					     "Assign one on the character Blueprint."), *GetName());
			}
		}
	}

	Stamina = MaxStamina;
	OnStaminaChanged.Broadcast(Stamina, MaxStamina);
}

void ATerraverseCharacter::SetupPlayerInputComponent(UInputComponent* PlayerInputComponent)
{
	Super::SetupPlayerInputComponent(PlayerInputComponent);

	UEnhancedInputComponent* Input = Cast<UEnhancedInputComponent>(PlayerInputComponent);
	if (!Input)
	{
		UE_LOG(LogTerraverse, Error,
			TEXT("Expected an EnhancedInputComponent. Check DefaultInputComponentClass in DefaultInput.ini."));
		return;
	}

	if (!InputConfig)
	{
		return;
	}

	if (InputConfig->MoveAction)
	{
		Input->BindAction(InputConfig->MoveAction, ETriggerEvent::Triggered, this, &ATerraverseCharacter::Input_Move);
	}
	if (InputConfig->LookMouseAction)
	{
		Input->BindAction(InputConfig->LookMouseAction, ETriggerEvent::Triggered, this, &ATerraverseCharacter::Input_LookMouse);
	}
	if (InputConfig->LookStickAction)
	{
		Input->BindAction(InputConfig->LookStickAction, ETriggerEvent::Triggered, this, &ATerraverseCharacter::Input_LookStick);
	}
	if (InputConfig->JumpAction)
	{
		Input->BindAction(InputConfig->JumpAction, ETriggerEvent::Started, this, &ACharacter::Jump);
		Input->BindAction(InputConfig->JumpAction, ETriggerEvent::Completed, this, &ACharacter::StopJumping);
	}
	if (InputConfig->SprintAction)
	{
		Input->BindAction(InputConfig->SprintAction, ETriggerEvent::Started, this, &ATerraverseCharacter::Input_SprintStart);
		Input->BindAction(InputConfig->SprintAction, ETriggerEvent::Completed, this, &ATerraverseCharacter::Input_SprintStop);
	}
	if (InputConfig->InteractAction)
	{
		Input->BindAction(InputConfig->InteractAction, ETriggerEvent::Started, this, &ATerraverseCharacter::Input_Interact);
	}
	if (InputConfig->PauseAction)
	{
		Input->BindAction(InputConfig->PauseAction, ETriggerEvent::Started, this, &ATerraverseCharacter::Input_Pause);
	}
}

void ATerraverseCharacter::Tick(const float DeltaSeconds)
{
	Super::Tick(DeltaSeconds);

	UpdateStamina(DeltaSeconds);

	TimeSinceInteractionScan += DeltaSeconds;
	if (TimeSinceInteractionScan >= InteractionScanInterval)
	{
		TimeSinceInteractionScan = 0.0f;
		ScanForInteractable();
	}
}

// ---------------------------------------------------------------------------
// Input
// ---------------------------------------------------------------------------

void ATerraverseCharacter::Input_Move(const FInputActionValue& Value)
{
	const FVector2D Axis = Value.Get<FVector2D>();
	if (!Controller || Axis.IsNearlyZero())
	{
		return;
	}

	// Move relative to where the camera is looking, flattened to the ground
	// plane so looking up a cliff does not slow the player down.
	const FRotator YawOnly(0.0f, Controller->GetControlRotation().Yaw, 0.0f);
	const FVector Forward = FRotationMatrix(YawOnly).GetUnitAxis(EAxis::X);
	const FVector Right = FRotationMatrix(YawOnly).GetUnitAxis(EAxis::Y);

	AddMovementInput(Forward, Axis.Y);
	AddMovementInput(Right, Axis.X);
}

void ATerraverseCharacter::Input_LookMouse(const FInputActionValue& Value)
{
	const FVector2D Axis = Value.Get<FVector2D>();
	if (!Controller)
	{
		return;
	}

	const UTerraverseGameUserSettings* Settings = UTerraverseGameUserSettings::GetTerraverseSettings();
	const float Sensitivity = Settings ? Settings->GetMouseLookSensitivity() : 1.0f;
	const float PitchSign = (Settings && Settings->GetInvertLookY()) ? -1.0f : 1.0f;

	// Mouse input is already a per-frame delta. Scaling it by DeltaTime here
	// would make the mouse feel slower at high framerates, which is backwards.
	AddControllerYawInput(Axis.X * Sensitivity);
	AddControllerPitchInput(Axis.Y * Sensitivity * PitchSign);
}

void ATerraverseCharacter::Input_LookStick(const FInputActionValue& Value)
{
	const FVector2D Axis = Value.Get<FVector2D>();
	UWorld* World = GetWorld();
	if (!Controller || !World)
	{
		return;
	}

	const UTerraverseGameUserSettings* Settings = UTerraverseGameUserSettings::GetTerraverseSettings();
	const float Sensitivity = Settings ? Settings->GetGamepadLookSensitivity() : 1.0f;
	const float PitchSign = (Settings && Settings->GetInvertLookY()) ? -1.0f : 1.0f;

	// A stick reports a held position, so the turn rate must be integrated
	// over time to stay identical at 30fps and 60fps. This is the whole reason
	// stick look is a separate action from mouse look.
	const float DeltaSeconds = World->GetDeltaSeconds();
	const float Scale = GamepadLookRateDegPerSec * Sensitivity * DeltaSeconds;

	AddControllerYawInput(ApplyLookCurve(Axis.X) * Scale);
	AddControllerPitchInput(ApplyLookCurve(Axis.Y) * Scale * PitchSign);
}

float ATerraverseCharacter::ApplyLookCurve(const float AxisValue) const
{
	// Exponential response: small stick movements stay precise for fine aiming
	// while full deflection still whips the camera around. Linear stick look is
	// the other classic reason a PC-tuned camera feels bad on a pad.
	const float Sign = FMath::Sign(AxisValue);
	return Sign * FMath::Pow(FMath::Abs(AxisValue), GamepadLookExponent);
}

void ATerraverseCharacter::Input_SprintStart(const FInputActionValue& /*Value*/)
{
	bWantsToSprint = true;
}

void ATerraverseCharacter::Input_SprintStop(const FInputActionValue& /*Value*/)
{
	bWantsToSprint = false;
}

void ATerraverseCharacter::Input_Interact(const FInputActionValue& /*Value*/)
{
	AActor* Target = FocusedInteractable.Get();
	if (!Target || !Target->Implements<UTerraverseInteractable>())
	{
		return;
	}

	if (ITerraverseInteractable::Execute_CanInteract(Target, this))
	{
		ITerraverseInteractable::Execute_Interact(Target, this);
	}
}

void ATerraverseCharacter::Input_Pause(const FInputActionValue& /*Value*/)
{
	if (ATerraversePlayerController* PC = Cast<ATerraversePlayerController>(GetController()))
	{
		PC->TogglePauseMenu();
	}
}

// ---------------------------------------------------------------------------
// Stamina
// ---------------------------------------------------------------------------

void ATerraverseCharacter::UpdateStamina(const float DeltaSeconds)
{
	const float PreviousStamina = Stamina;

	// Sprinting requires intent, stamina, and actually moving on the ground --
	// holding sprint while standing still should not drain the bar.
	const bool bMovingOnGround = !GetCharacterMovement()->IsFalling()
		&& GetVelocity().SizeSquared2D() > FMath::Square(10.0f);

	const bool bCanSprintNow = bWantsToSprint && bMovingOnGround && Stamina > 0.0f;

	if (bCanSprintNow)
	{
		Stamina = FMath::Max(0.0f, Stamina - StaminaDrainPerSec * DeltaSeconds);
		TimeSinceSprintEnded = 0.0f;
	}
	else
	{
		TimeSinceSprintEnded += DeltaSeconds;
		if (TimeSinceSprintEnded >= StaminaRegenDelay)
		{
			Stamina = FMath::Min(MaxStamina, Stamina + StaminaRegenPerSec * DeltaSeconds);
		}
	}

	if (bCanSprintNow != bIsSprinting)
	{
		bIsSprinting = bCanSprintNow;
		GetCharacterMovement()->MaxWalkSpeed = bIsSprinting ? SprintSpeed : WalkSpeed;
	}

	if (!FMath::IsNearlyEqual(PreviousStamina, Stamina))
	{
		OnStaminaChanged.Broadcast(Stamina, MaxStamina);
	}
}

// ---------------------------------------------------------------------------
// Interaction
// ---------------------------------------------------------------------------

void ATerraverseCharacter::ScanForInteractable()
{
	UWorld* World = GetWorld();
	if (!World || !Controller)
	{
		SetFocusedInteractable(nullptr);
		return;
	}

	// Trace from the camera, not the character, so the prompt matches what the
	// player is actually looking at in a third-person view.
	const FVector Start = FollowCamera->GetComponentLocation();
	const FVector End = Start + FollowCamera->GetForwardVector() * InteractionRange;

	FCollisionQueryParams Params(SCENE_QUERY_STAT(TerraverseInteractionScan), /*bTraceComplex=*/false, this);
	Params.AddIgnoredActor(this);

	// A sphere sweep rather than a line: a line trace makes small pickups
	// frustrating to target with a stick, where fine aim is expensive.
	FHitResult Hit;
	const bool bHit = World->SweepSingleByChannel(
		Hit,
		Start,
		End,
		FQuat::Identity,
		ECC_Visibility,
		FCollisionShape::MakeSphere(InteractionRadius),
		Params);

	AActor* Candidate = bHit ? Hit.GetActor() : nullptr;

	if (Candidate
		&& Candidate->Implements<UTerraverseInteractable>()
		&& ITerraverseInteractable::Execute_CanInteract(Candidate, this))
	{
		SetFocusedInteractable(Candidate);
	}
	else
	{
		SetFocusedInteractable(nullptr);
	}
}

void ATerraverseCharacter::SetFocusedInteractable(AActor* NewFocus)
{
	if (FocusedInteractable.Get() == NewFocus)
	{
		return;
	}

	FocusedInteractable = NewFocus;
	OnFocusedInteractableChanged.Broadcast(NewFocus);
}

void ATerraverseCharacter::ApplyRestoredTransform(const FTransform& InTransform)
{
	SetActorTransform(InTransform, /*bSweep=*/false, nullptr, ETeleportType::TeleportPhysics);

	// The controller owns camera rotation, so restoring the actor transform
	// alone would drop the player back in facing the wrong way.
	if (AController* OwningController = GetController())
	{
		OwningController->SetControlRotation(InTransform.GetRotation().Rotator());
	}
}
