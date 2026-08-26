// Copyright Terraverse. All Rights Reserved.

#include "Input/TerraverseInputDeviceSubsystem.h"
#include "Terraverse.h"

void UTerraverseInputDeviceSubsystem::Initialize(FSubsystemCollectionBase& Collection)
{
	Super::Initialize(Collection);

	// PC boots to keyboard glyphs until a pad is touched; console stays on pad.
#if PLATFORM_DESKTOP
	CurrentDevice = ETerraverseInputDevice::KeyboardMouse;
#else
	CurrentDevice = ETerraverseInputDevice::Gamepad;
#endif

	UE_LOG(LogTerraverse, Log, TEXT("InputDeviceSubsystem initialised, assuming %s"),
		CurrentDevice == ETerraverseInputDevice::Gamepad ? TEXT("Gamepad") : TEXT("KeyboardMouse"));
}

void UTerraverseInputDeviceSubsystem::Deinitialize()
{
	OnInputDeviceChanged.Clear();
	Super::Deinitialize();
}

void UTerraverseInputDeviceSubsystem::NotifyInputFromDevice(const bool bFromGamepad)
{
	const ETerraverseInputDevice Incoming = bFromGamepad
		? ETerraverseInputDevice::Gamepad
		: ETerraverseInputDevice::KeyboardMouse;

	bHasReceivedAnyInput = true;
	SetCurrentDevice(Incoming);
}

void UTerraverseInputDeviceSubsystem::SetCurrentDevice(const ETerraverseInputDevice NewDevice)
{
	if (NewDevice == CurrentDevice)
	{
		return;
	}

	CurrentDevice = NewDevice;

	UE_LOG(LogTerraverse, Verbose, TEXT("Input device changed to %s"),
		NewDevice == ETerraverseInputDevice::Gamepad ? TEXT("Gamepad") : TEXT("KeyboardMouse"));

	OnInputDeviceChanged.Broadcast(NewDevice);
}
