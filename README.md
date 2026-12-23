# SilksongSkinForge

A standalone tool to convert unpacked **Hollow Knight: Silksong** skins (individual sprite frames) into packed **tk2d** sprite atlases compatible with **PerHornetSkin**, **Stitchwork**, and **Silksong Customizer**.

## Features
- Packs individual unpacked PNG frames back into standard `tk2d` sprite sheets.
- Preserves original UV coordinates, sprite rotations, and unmodified base textures.
- Automatically transfers `Texture2D` UI/HUD assets and `.webm` files.
- Interactive folder selection with a real-time progress bar and conversion log.

## How to Use
1. Run **`SilksongSkinForge.exe`**.
2. Click **Browse...** to select your **Source Skin Folder** (the folder containing the unpacked sprite folders such as `Knight`, `T2D`, etc.).
3. Click **Browse...** to choose your **Destination Folder** (e.g., `BepInEx\plugins\PerHornetSkin`).
4. Click **START CONVERSION** and retrieve your ready-to-use `tk2d` skin folder once finished.
