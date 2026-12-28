# SPT Essentials 2.0.0

SPT 5.0.x release, tested with **SPT 5.0.1** and **EFT 1.3.5.1-48982**.
Requires **WTT-ClientCommonLib and WTT-ServerCommonLib 4.0.x**; tested with 4.0.0.

## Changes

- Ported the client and server components from SPT 4.1 to SPT 5 and IL2CPP.
- Added Attachment Mover: a collapsible English menu with attachment search, position/rotation sliders, automatic saving for real weapons and EFT weapon-preset integration. Open with F8. Layouts are stored per profile and used for weapon models and inventory images.
- Restored general raid modding with a Leatherman: tool-moddable parts, handguards, pistol grips and charging handles. Normal weapon and attachment compatibility still applies.
- Rebuilt and corrected the Breaching Charge model, materials and inventory icon. A bound quick-slot key places the charge on the aimed-at door instead of equipping it.
- Removed the item discard restrictions that prevented backpack transfers when carrying a Breaching Charge or tripwire installation kit.
- Arranged the six Special Slots around a free camera cell: slots 1–3 on the first row, camera / slots 4–5 on the second, and slot 6 on the third.
- Removed repeated global asset scans that caused raid stutter.
- Preserved Field Repair, Quickload Mag Saver, Raid Pause, Smart Air Filter, Compact HUD, tripwire kit recovery, Breacher, raid-long pain relief and sprinting while healing.
- Removed Custom Reticles.
- F12 entry: **Senze - SPT-Essentials**.

## Updating and settings

Close both the game and server before installing. Extract the archive into the main SPT folder. Both mod folders are required. Preserve your saved Attachment Mover layouts and local configuration when upgrading; back up custom compatibility rules before replacing packaged examples.

Changes to server-side modules require restarting both the server and game. Existing users can keep their settings and layouts from the SPT 5 preview builds. Direct migration of SPT 4.1 profiles/configuration is not covered by this release.

## Compatibility and test scope

The main features were checked in game during the SPT 5 port, including Attachment Mover, raid modding, backpack transfers with both tools, the Special Slots layout, Compatibility Rules and pain-relief behavior. This does not certify every weapon, door or interaction with another mod.

- Continuous Load Ammo integration is optional and has not been verified with a matching SPT 5 version. It is inactive when that mod is absent.
- FIKA, NVG Sight Dimmer and SVM custom-pocket integration have not been separately verified on SPT 5.
- Attachment layout restoration after insurance returns has automated ID-remapping coverage but has not been separately confirmed in game.
- The update-check notification and its disable option were not separately exercised during gameplay acceptance.

See README.md for controls, modules, installation and credits. License notices are included in LICENSE, THIRD-PARTY-NOTICES.md and licenses/.
