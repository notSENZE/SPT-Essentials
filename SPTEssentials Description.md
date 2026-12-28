> SPT Essentials 2.0.0 for SPT 5.0.x. Tested with SPT 5.0.1 and EFT 1.3.5.1-48982. See RELEASE-NOTES.md for changes and compatibility notes.

# IMPORTANT NOTE
My mods will no longer be available on The Forge.
According to their rules, you won’t receive support if you’ve installed mods that weren’t published there. You’ll be advised to uninstall these (my) mods or be denied support altogether.
If you have any issues with my mods, please contact me directly on Discord.

**Discord Name:** *@obviously.senze*  
**My Discord server:** https://discord.gg/PD5TPQFKpa


# SPT ESSENTIALS

“SPT Essentials” is a type of mod pack that includes many different, modular mods that can be turned on and off in the F12 menu,
allowing you to choose which ones should remain active.

**SPT version:** 5.0.1 (IL2CPP), game build 1.3.5.1-48982

**Dependencies:** [WTT-ClientCommonLib and WTT-ServerCommonLib 4.0.x](https://github.com/ArysWasTaken/WeaponTemplateToolbox), both required. Tested with version 4.0.0.

**Optional integrations:** Continuous Load Ammo, NVG Sight Dimmer and SVM custom pockets. These integrations have not been separately verified on SPT 5.

**FIKA:** not tested; compatibility is not confirmed
**License**: MIT

# WHAT IS INCLUDED

- **Field Repair** adds the Field Armor Repair Kit. During a raid, drag it onto compatible damaged armor to repair it immediately. Its remaining points update on the item as soon as they are used. Outside raids, the normal repair screen is left alone.
- **Quickload Mag Saver** tries to place the old magazine in a free rig, pocket or inventory grid during a quick reload. When there is no room, the magazine still drops as usual.
- **Raid Pause** freezes a solo raid, including the raid timer and time of day. The default key is `Down Arrow`.
- **Smart Air Filter** makes the Hideout air filter consume resources only while your PMC is in a raid.
- **Expanded Special Slots** adds three more Special Slots and arranges all six in a compact grid with a free cell for the camera slot.
- **Compatibility Rules** lets you extend item, container, Special Slot, weapon and attachment filters through one readable JSONC file.
- **Compact HUD** shows total health, energy, hydration and grenades that are ready in your rig or pockets. It can be moved, scaled and arranged horizontally or vertically.
[![CHUD.png](https://i.postimg.cc/SRffTmss/CHUD.png)](https://postimg.cc/tn767QFQ)
- **Attachment Mover** adds an independently written, collapsible attachment list with six position and rotation sliders, a search field and integration with EFT weapon presets. Open a weapon preview or the inventory and press `F8`. Position is in millimetres; rotation is in degrees. Changes to real weapons are saved automatically. Edit Preset uses an independent draft: use EFT Save to save a preset and Assemble to apply it to the real weapon. Weapon models and images use the same mounting-point layout.
- **Keep Tripwire Installation Kit** drops one recovered installation kit beside a tripwire after disarming it with a Leatherman Multitool. Pick the kit up from the ground.
- **Breacher** lets you shoot open the lock of a hinged door, including metal and barred doors. This requires the Door Breacher Shotgun. Normal locked doors take four hits with either 12/70 door breacher .50 BMG slugs or 12/70 AP-20 superslugs. Marked Rooms take six AP-20 superslugs. The RShG-2 opens a directly hit door with one explosive shot, without requiring a lock hit. The module also adds a Breaching Charge with a five-second fuse. A bound quick-slot key places it on the aimed-at door instead of trying to equip it as a normal item. It can be attached to regular, keycard and sliding doors, and removed again by holding `F` for one second while there is room in your inventory. Extraction doors and scripted map gates are deliberately left alone. The charge appears in suitable loot containers and on the Flea Market with a base price of 350,000 roubles.
- **Raid-Long Pain Relief** makes the pain-relief effect from Ibuprofen and Morphine last for the full raid. Their consumption, number of uses and original side effects remain unchanged.
- **Sprint While Healing** lets you sprint while using normal medical items. Surgery remains restricted, including CMS and Surv12, and ordinary sprint limitations such as damaged legs still apply.
- **Sprint While Packing Magazines** removes the sprint and movement-speed restrictions from Continuous Load Ammo while that mod is filling a magazine outside the inventory. Continuous Load Ammo remains responsible for the actual loading process and is not required for the rest of SPT Essentials.
- **Raid Moddable** lets you install or remove tool-moddable attachments, handguards, pistol grips and charging handles during a raid while carrying a Leatherman Multitool. Normal weapon, slot and attachment compatibility rules still apply. Removing a vital part can leave the weapon unusable until it is assembled again.
- **Update Check** checks my GitHub releases when the server starts and prints a message when a newer SPT Essentials version is available. It can be disabled in the F12 menu.

# INSTALLATION AND SETTINGS

Close the game and server, then copy the contents of the release into your main SPT folder and allow Windows to merge the folders. Install both the client and server parts of WTT CommonLib first.

When updating an existing installation, keep the same mod folders and preserve your configuration, the server mod's `attachment-layouts` folder and `BepInEx/config/SPTEssentials`. Back up your custom `config/compat/compatibility.jsonc` before replacing packaged configuration examples. The release does not contain personal configuration or saved layouts.

The F12 entry is **Senze - SPT-Essentials**.

Press `F12` in game to enable or disable individual modules and adjust Raid Pause or Compact HUD. Compact HUD uses `F10` for edit mode and `F9` to restore its default position.

Sprint While Packing Magazines only does anything when Continuous Load Ammo is installed; it does not replace that mod.

Field Repair, Smart Air Filter, Expanded Special Slots, Compatibility Rules, Breacher and Raid-Long Pain Relief also change server-side behavior. Update Check runs when the server starts. Restart both the SPT server and the game after changing one of those switches.

Compatibility rules live here:

```text
SPT_Runtime/user/mods/SENZE - SPT Essentials.Server/config/compat/compatibility.jsonc
```

The file contains commented examples. Add your template IDs, keep `REPLACE` set to `false` unless you intentionally want to clear an existing filter, then restart SPT.

If you previously installed my standalone Compact HUD, remove it before using SPT Essentials. I have included that functionality here, so running both versions would load it twice.

Attachment Mover stores layouts per profile in the server mod's `attachment-layouts` folder. `BepInEx/config/SPTEssentials/attachments.json` remains a local backup and preserves older imported layouts; its previous version is retained as `.bak`. Custom Reticles has been removed.

# LICENSE

I release my contributions to SPT Essentials under the [MIT License](LICENSE). You may use, modify and redistribute them as long as you keep the applicable copyright and license notices.

Raid Pause and Smart Air Filter include adaptations of separately copyrighted MIT-licensed work. I preserve those original notices in `THIRD-PARTY-NOTICES.md` and the `licenses` folder. The permissions I received from netVnum and Utjan are also recorded there.

# CREDITS

I adapted and reimplemented **Raid Pause** for SPT 4.1.5 based on the MIT-licensed [Pause](https://github.com/netvnum/Pause), currently maintained by **netVnum** and originally created by **swaffordm**. My implementation uses the same underlying pause and timer-correction ideas, but I restructured it for SPT Essentials and the current game version. I also received explicit permission from **netVnum** to adapt and include Pause in SPT Essentials.

I adapted and reimplemented **Smart Air Filter** for SPT 4.1.5 based on the MIT-licensed [AirFilterQOL](https://github.com/Utjan/AirFilterQOL) and [SPTAirFilterQOLClientMod](https://github.com/Utjan/SPTAirFilterQOLClientMod) by **Utjan**. My implementation follows their core approach of stopping air-filter drain outside a PMC raid and adds its own client-side safeguard. I also received explicit permission from **Utjan** to adapt and include this functionality in SPT Essentials. The AirFilterQOL license names **Jehree** as its copyright holder.

I wrote **Compact HUD** independently as a lightweight take on the general HUD concept popularized by [Game Panel HUD](https://github.com/kmyuhkyuk/GamePanelHUD) by **kmyuhkyuk**. I did not copy, modify or distribute any Game Panel HUD code, assets, localization or dependencies.

Compact HUD uses the unmodified **HarmonyOS Sans Black** font. Copyright 2021 Huawei Device Co., Ltd. It is included under the HarmonyOS Sans Fonts License Agreement, whose full text is provided in `licenses/HarmonyOS-Sans-License.txt`.

I wrote **Breacher** independently for SPT Essentials. It uses SPT's own hit and door behavior and contains no code from another door-breaching mod.

**Sprint While Packing Magazines** is an independently written compatibility patch. It contains no Continuous Load Ammo code and only prevents that mod from applying its sprint and movement-speed restrictions when it is detected.

The Breaching Charge uses a legally purchased [**Sticky Bomb Low-Poly**](https://www.cgtrader.com/3d-models/military/other/sticky-bomb-low-poly) model by **Artistic-Studios** under the CGTrader Royalty Free License. I distribute only the compiled in-game AssetBundle; the seller's original FBX, OBJ, Blend, GLB and texture source files are not included in the repository or release.

I include the applicable MIT notices for Pause and AirFilterQOL in `THIRD-PARTY-NOTICES.md` and the `licenses` folder. Field Repair, Quickload Mag Saver and the remaining SPT Essentials modules are my own implementations.


---

> INFO: I originally made Compact HUD primarily for my own use and never really intended to publish it. However, after seeing how popular [Game Panel HUD](https://sp-mod.com/mod/456/game-panel-hud) by [kmyuhkyuk](https://sp-mod.com/user/4974/kmyuhkyuk) had become, I decided to share my smaller take on the idea.

> Full credit for the original concept and inspiration goes to [kmyuhkyuk](https://sp-mod.com/user/4974/kmyuhkyuk). Compact HUD is an independent implementation and contains no code or assets from Game Panel HUD. If developer of the original mod resumes wants me to remove the module from the mod, I will do so immediately.

# AI TRANSPARENCY

Just to be completely open about it: I’m not a trained software developer, and I don’t understand every single part of the code yet. I’m learning as I go.

A large part of the code was implemented with the help of Codex. It also helps me find the right classes and APIs, read telemetry logs, track down bugs and work on the documentation.

The idea behind the mod, its features, balancing, design decisions and the final say on what gets released all come from me. I don’t simply take generated code and throw it into a release.

New features are tested in-game, checked through logs and, whenever something is unclear, compared against the public SPT source code. If something cannot be properly verified or tested, it gets put aside for later.

That doesn’t mean mistakes can’t happen, especially while I’m still learning. At the end of the day, though, I’m responsible for the mod I publish and for the decisions made along the way, not the tool I used to help build it.

I know that AI-assisted mods are a touchy subject in parts of the community, and I understand why. That’s exactly why I want to be honest about how AI was used here.

The source code is publicly available, and constructive code reviews, specific suggestions and reproducible bug reports are always welcome.

# SUPPORT ME

If you enjoy my work and want to support it, you can find me on [Ko-fi](https://ko-fi.com/not_senze).
