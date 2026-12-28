# Twin-Bell Alarm Clock Repair Level — Setup & Build Guide

## 1. Imported Assets
- **Models (`Assets/Models/Clock/`):**
  - `clock_broken.glb`, `clock_broken_exploded.glb`
  - `clock_correct.glb`, `clock_correct_exploded.glb`
- **Textures (`Assets/Textures/Clock/`):**
  - `clock_dirt_overlay_casing.png`
- **Generated Prefabs (`Assets/Prefabs/Clock/`):**
  - `Clock_Broken.prefab`, `Clock_Correct.prefab`, `Clock_Broken_Exploded.prefab`, `Clock_Correct_Exploded.prefab`
- **ScriptableObject:** `Assets/ScriptableObjects/ClockLevelData.asset` (`LevelData`)

## 2. Scene Setup Steps
1. Open Unity (`6000.6.12f1` URP) and select **Crazy Repair > Clock > Build & Verify Clock Level** from the top menu.
2. This imports/updates all 4 clock prefabs with GPU-instanced materials, verifies all 44 named nodes (`Clock`, `Front_Bezel`, `Dial_Face`, `Hands`, `Movement`, `Bell_Set`, `Rear_Casing`, `Screws`, etc.), and builds `Assets/Scenes/ClockGameScene.unity`.
3. Open `Assets/Scenes/ClockGameScene.unity` and press **Play** (set Game View to `1080x1920 Portrait`).

## 3. Build for Android / iOS
1. Open **File > Build Profiles** (or **Build Settings**).
2. Confirm `HomeScene.unity`, `WorkshopScene.unity`, `ReassembleScene.unity`, and `ClockGameScene.unity` are listed in **Scenes In Build**.
3. Select **Android** (or **iOS**), ensure **Default Orientation** is `Portrait` in **Player Settings**, and click **Build** (`ScrubNFix.apk`).

## 4. Assumptions & Optional Assets
- **Audio Clips:** No `.wav`/`.mp3` files were included in the project; `RepairAudioManager` synthesizes procedural `Clock_GearClick`, `Clock_SpringTwang`, `Clock_TickTock`, `Clock_BellRing`, `Ratchet_Tick`, and `Sponge_Scrub` SFX at runtime. Drop custom `.wav` clips into `Assets/Resources/Audio/` with matching names to override any sound.
- **Tools:** Reuses existing `Assets/Models/Tools/workshop_screwdriver.glb` and `workshop_cleaning_sponge.glb`.
