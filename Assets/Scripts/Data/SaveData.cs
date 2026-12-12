using System;
using System.Collections.Generic;
using UnityEngine;

namespace DeliveryLife
{
    /// <summary>One purchased upgrade level. Lists replace dictionaries for JsonUtility.</summary>
    [Serializable]
    public class UpgradeEntry
    {
        public string vehicle;
        public string stat;
        public int level;

        public UpgradeEntry()
        {
        }

        public UpgradeEntry(string vehicle, string stat, int level)
        {
            this.vehicle = vehicle;
            this.stat = stat;
            this.level = level;
        }
    }

    /// <summary>
    /// Versioned player save (schema v2). Plain serializable data only;
    /// SaveService owns IO, migration and recovery.
    /// </summary>
    [Serializable]
    public class SaveData
    {
        public const int CurrentVersion = 2;

        public int version = CurrentVersion;
        public string playerName = "Courier";

        [Header("Progression")]
        public int cash;
        public int xp;
        public int level = 1;
        public int reputation;

        [Header("Ownership")]
        public List<string> ownedVehicles = new List<string> { "Bicycle" };
        public string selectedVehicle = "Bicycle";
        public List<string> unlockedDistricts = new List<string> { "neighborhood" };
        public List<UpgradeEntry> upgrades = new List<UpgradeEntry>();

        [Header("Mission bookkeeping")]
        public List<string> settledMissionIds = new List<string>();
        public List<string> completedMissions = new List<string>();
        public List<string> achievements = new List<string>();

        [Header("Business")]
        public int employees;
        public int businessLevel;

        [Header("Customization")]
        public string outfit = "Default";
        public string helmet = "None";
        public string bag = "Red";
        public string paint = "Blue";

        [Header("Settings")]
        public bool tutorialDone;
        public float musicVolume = 0.8f;
        public float sfxVolume = 0.8f;
        public float vehicleVolume = 0.8f;
        public float environmentVolume = 0.8f;
        public float voiceVolume = 0.8f;
        public bool vibration = true;
        public bool reducedMotion;
        public bool leftHanded;
        public int graphicsQuality = 1;
        public float steeringSensitivity = 1f;

        [Header("Lifetime stats")]
        public long lastSavedUnix;
        public int totalDeliveries;
        public int totalEarnings;
        public int totalFines;
        public int cleanDeliveries;
        public float bestDeliverySeconds;

        /// <summary>
        /// Repairs null/empty collections and out-of-range values after a load
        /// or migration. Safe to call repeatedly; never throws.
        /// </summary>
        public void Sanitize()
        {
            if (string.IsNullOrEmpty(playerName)) playerName = "Courier";
            if (cash < 0) cash = 0;
            if (xp < 0) xp = 0;
            if (level < 1) level = 1;
            if (reputation < 0) reputation = 0;

            if (ownedVehicles == null) ownedVehicles = new List<string>();
            if (ownedVehicles.Count == 0) ownedVehicles.Add(VehicleType.Bicycle.ToString());
            if (string.IsNullOrEmpty(selectedVehicle)) selectedVehicle = ownedVehicles[0];
            if (!ownedVehicles.Contains(selectedVehicle)) selectedVehicle = ownedVehicles[0];

            if (unlockedDistricts == null) unlockedDistricts = new List<string>();
            if (unlockedDistricts.Count == 0) unlockedDistricts.Add("neighborhood");

            if (upgrades == null) upgrades = new List<UpgradeEntry>();
            if (settledMissionIds == null) settledMissionIds = new List<string>();
            if (completedMissions == null) completedMissions = new List<string>();
            if (achievements == null) achievements = new List<string>();

            if (employees < 0) employees = 0;
            if (businessLevel < 0) businessLevel = 0;

            if (string.IsNullOrEmpty(outfit)) outfit = "Default";
            if (string.IsNullOrEmpty(helmet)) helmet = "None";
            if (string.IsNullOrEmpty(bag)) bag = "Red";
            if (string.IsNullOrEmpty(paint)) paint = "Blue";

            musicVolume = Mathf.Clamp01(musicVolume);
            sfxVolume = Mathf.Clamp01(sfxVolume);
            vehicleVolume = Mathf.Clamp01(vehicleVolume);
            environmentVolume = Mathf.Clamp01(environmentVolume);
            voiceVolume = Mathf.Clamp01(voiceVolume);
            graphicsQuality = Mathf.Clamp(graphicsQuality, 0, 2);
            if (steeringSensitivity <= 0f) steeringSensitivity = 1f;
            steeringSensitivity = Mathf.Clamp(steeringSensitivity, 0.25f, 3f);

            if (totalDeliveries < 0) totalDeliveries = 0;
            if (totalEarnings < 0) totalEarnings = 0;
            if (totalFines < 0) totalFines = 0;
            if (cleanDeliveries < 0) cleanDeliveries = 0;
            if (bestDeliverySeconds < 0f) bestDeliverySeconds = 0f;
        }
    }
}
