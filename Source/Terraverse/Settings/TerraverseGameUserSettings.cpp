// Copyright Terraverse. All Rights Reserved.

#include "Settings/TerraverseGameUserSettings.h"

#include "Engine/Engine.h"
#include "Terraverse.h"

namespace TerraverseSettingsDefaults
{
	constexpr float MouseSensitivity = 1.0f;
	constexpr float GamepadSensitivity = 1.0f;
	constexpr bool InvertLookY = false;
	constexpr bool SubtitlesEnabled = true;

	// 5% inset by default. Xbox and PlayStation both require the player to be
	// able to adjust this, and both require critical UI to sit inside the
	// title-safe area on a TV that overscans.
	constexpr float SafeZonePadding = 0.05f;

	constexpr float MinSensitivity = 0.05f;
	constexpr float MaxSensitivity = 5.0f;
	constexpr float MaxSafeZonePadding = 0.15f;
}

UTerraverseGameUserSettings::UTerraverseGameUserSettings()
{
	SetToDefaults();
}

UTerraverseGameUserSettings* UTerraverseGameUserSettings::GetTerraverseSettings()
{
	if (!GEngine)
	{
		return nullptr;
	}

	return Cast<UTerraverseGameUserSettings>(GEngine->GetGameUserSettings());
}

void UTerraverseGameUserSettings::SetToDefaults()
{
	Super::SetToDefaults();

	MouseLookSensitivity = TerraverseSettingsDefaults::MouseSensitivity;
	GamepadLookSensitivity = TerraverseSettingsDefaults::GamepadSensitivity;
	bInvertLookY = TerraverseSettingsDefaults::InvertLookY;
	bSubtitlesEnabled = TerraverseSettingsDefaults::SubtitlesEnabled;
	SafeZonePadding = TerraverseSettingsDefaults::SafeZonePadding;

	// Console players overwhelmingly pick the smoother option when asked, so
	// default there and let Quality be opt-in.
	PerformanceMode = ETerraversePerformanceMode::Performance;
}

void UTerraverseGameUserSettings::ApplyNonResolutionSettings()
{
	Super::ApplyNonResolutionSettings();

	// Clamp on apply rather than only on set: config files are hand-editable on
	// PC, and a sensitivity of 900 read off disk should not ship into gameplay.
	MouseLookSensitivity = FMath::Clamp(MouseLookSensitivity,
		TerraverseSettingsDefaults::MinSensitivity, TerraverseSettingsDefaults::MaxSensitivity);
	GamepadLookSensitivity = FMath::Clamp(GamepadLookSensitivity,
		TerraverseSettingsDefaults::MinSensitivity, TerraverseSettingsDefaults::MaxSensitivity);
	SafeZonePadding = FMath::Clamp(SafeZonePadding, 0.0f, TerraverseSettingsDefaults::MaxSafeZonePadding);
}

void UTerraverseGameUserSettings::SetMouseLookSensitivity(const float NewValue)
{
	MouseLookSensitivity = FMath::Clamp(NewValue,
		TerraverseSettingsDefaults::MinSensitivity, TerraverseSettingsDefaults::MaxSensitivity);
}

void UTerraverseGameUserSettings::SetGamepadLookSensitivity(const float NewValue)
{
	GamepadLookSensitivity = FMath::Clamp(NewValue,
		TerraverseSettingsDefaults::MinSensitivity, TerraverseSettingsDefaults::MaxSensitivity);
}

void UTerraverseGameUserSettings::SetInvertLookY(const bool bNewValue)
{
	bInvertLookY = bNewValue;
}

void UTerraverseGameUserSettings::SetSubtitlesEnabled(const bool bNewValue)
{
	bSubtitlesEnabled = bNewValue;
}

void UTerraverseGameUserSettings::SetSafeZonePadding(const float NewValue)
{
	SafeZonePadding = FMath::Clamp(NewValue, 0.0f, TerraverseSettingsDefaults::MaxSafeZonePadding);
}

void UTerraverseGameUserSettings::SetPerformanceMode(const ETerraversePerformanceMode NewMode)
{
	if (PerformanceMode == NewMode)
	{
		return;
	}

	PerformanceMode = NewMode;
	ApplyPlatformDefaults();
}

void UTerraverseGameUserSettings::ApplyPlatformDefaults()
{
	const bool bPerformance = (PerformanceMode == ETerraversePerformanceMode::Performance);

#if PLATFORM_DESKTOP
	// PC hardware is unknown, so let the engine measure it and pick a tier.
	// The player can still override every individual setting afterwards.
	RunHardwareBenchmark();
	ApplyHardwareBenchmarkResults();

	SetFrameRateLimit(0.0f);
#else
	// Fixed, known hardware: skip the benchmark and apply a hand-tuned profile.
	// These numbers are a starting point -- replace them with whatever your own
	// profiling on real dev kits says, and expect them to differ per SKU
	// (base console vs. the mid-gen refresh).
	ScalabilityQuality.SetFromSingleQualityLevel(bPerformance ? 2 : 3);
	SetFrameRateLimit(bPerformance ? 60.0f : 30.0f);
#endif

	// VSync is not optional on a TV: tearing is a common cert rejection.
	SetVSyncEnabled(!PLATFORM_DESKTOP);

	ApplySettings(/*bCheckForCommandLineOverrides=*/false);

	UE_LOG(LogTerraverse, Log, TEXT("Applied platform defaults (mode=%s, framerate limit=%.0f)"),
		bPerformance ? TEXT("Performance") : TEXT("Quality"), GetFrameRateLimit());
}
