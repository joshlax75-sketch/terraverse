// Copyright Terraverse. All Rights Reserved.

#pragma once

#include "CoreMinimal.h"
#include "GameFramework/GameUserSettings.h"
#include "TerraverseGameUserSettings.generated.h"

/** Console players pick a mode; PC players get the full scalability sliders. */
UENUM(BlueprintType)
enum class ETerraversePerformanceMode : uint8
{
	/** Locked 60fps, dynamic resolution, lower shadow/GI quality. */
	Performance,
	/** 30fps target, full resolution, higher Lumen and shadow settings. */
	Quality
};

/**
 * Game-specific settings that live alongside Unreal's built-in scalability.
 *
 * Registered via GameUserSettingsClassName in DefaultEngine.ini, so
 * UGameUserSettings::GetGameUserSettings() already returns this class.
 */
UCLASS(BlueprintType)
class TERRAVERSE_API UTerraverseGameUserSettings : public UGameUserSettings
{
	GENERATED_BODY()

public:
	UTerraverseGameUserSettings();

	/** Null-safe accessor; returns nullptr before the engine has initialised settings. */
	UFUNCTION(BlueprintPure, Category = "Terraverse|Settings")
	static UTerraverseGameUserSettings* GetTerraverseSettings();

	virtual void SetToDefaults() override;
	virtual void ApplyNonResolutionSettings() override;

	// --- Look ---------------------------------------------------------------

	UFUNCTION(BlueprintPure, Category = "Terraverse|Settings")
	float GetMouseLookSensitivity() const { return MouseLookSensitivity; }

	UFUNCTION(BlueprintCallable, Category = "Terraverse|Settings")
	void SetMouseLookSensitivity(float NewValue);

	UFUNCTION(BlueprintPure, Category = "Terraverse|Settings")
	float GetGamepadLookSensitivity() const { return GamepadLookSensitivity; }

	UFUNCTION(BlueprintCallable, Category = "Terraverse|Settings")
	void SetGamepadLookSensitivity(float NewValue);

	UFUNCTION(BlueprintPure, Category = "Terraverse|Settings")
	bool GetInvertLookY() const { return bInvertLookY; }

	UFUNCTION(BlueprintCallable, Category = "Terraverse|Settings")
	void SetInvertLookY(bool bNewValue);

	// --- Accessibility ------------------------------------------------------

	/**
	 * Cert submissions increasingly ask about accessibility provisions, and
	 * subtitles are the cheapest one to get right from day one -- retrofitting
	 * them after the dialogue system exists is far more work.
	 */
	UFUNCTION(BlueprintPure, Category = "Terraverse|Settings")
	bool GetSubtitlesEnabled() const { return bSubtitlesEnabled; }

	UFUNCTION(BlueprintCallable, Category = "Terraverse|Settings")
	void SetSubtitlesEnabled(bool bNewValue);

	/** 0..1 fraction of the screen edge reserved as unsafe. TV overscan needs this. */
	UFUNCTION(BlueprintPure, Category = "Terraverse|Settings")
	float GetSafeZonePadding() const { return SafeZonePadding; }

	UFUNCTION(BlueprintCallable, Category = "Terraverse|Settings")
	void SetSafeZonePadding(float NewValue);

	// --- Performance --------------------------------------------------------

	UFUNCTION(BlueprintPure, Category = "Terraverse|Settings")
	ETerraversePerformanceMode GetPerformanceMode() const { return PerformanceMode; }

	UFUNCTION(BlueprintCallable, Category = "Terraverse|Settings")
	void SetPerformanceMode(ETerraversePerformanceMode NewMode);

	/**
	 * Picks a scalability baseline appropriate to the running hardware.
	 * On PC this runs the engine benchmark; on console it applies the fixed
	 * profile for the performance mode, because a console's hardware is known
	 * and benchmarking it on first boot just wastes the player's time.
	 */
	UFUNCTION(BlueprintCallable, Category = "Terraverse|Settings")
	void ApplyPlatformDefaults();

private:
	UPROPERTY(Config)
	float MouseLookSensitivity;

	UPROPERTY(Config)
	float GamepadLookSensitivity;

	UPROPERTY(Config)
	bool bInvertLookY;

	UPROPERTY(Config)
	bool bSubtitlesEnabled;

	UPROPERTY(Config)
	float SafeZonePadding;

	UPROPERTY(Config)
	ETerraversePerformanceMode PerformanceMode;
};
