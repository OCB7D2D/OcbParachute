# OCB Parachute Mod - 7 Days to Die (V3.4) Addon

Adds a Parachute you can deploy when Mid-Air. Unlocked with
Armor Crafting Skill Level 50. You need to craft the Backpack
and put it into your chest armor in order to use deployable
parachute items from your hotbar. Needs EAC Disabled!

Required on client and server for multiplayer (WIP).

![Parachute from the Sky](Screens/in-game-parachute-1.jpg)

[![GitHub CI Compile Status][4]][3]

## Download and Install

End-Users are encouraged to download my mods from [NexusMods][5].  
Every download there helps me to buy stuff for mod development.

Otherwise please use one of the [official releases][2] here.  
Only clone or download the repo if you know what you do!

## Changelog

### Version 0.7.0

- Update for 7 Days to Die V3.4, older game versions are no longer supported
- Fix the parachute entity not loading with the new V3.4 XML format
- Update all translations to the V3.4 localization format
- Reject invalid parachute deploy and despawn requests in multiplayer
- Spawn multiplayer parachutes at the position the server has for the player
- Get your parachute item back if a deployment fails or gets rejected
- Show a warning if the server does not confirm your parachute deployment
- Retry unanswered deployments without ever spawning a second parachute
- Play the parachute opening and flutter sounds for multiplayer clients too
- Fix the position of the parachute canopy collision box

### Version 0.6.1

- Update for 7D2D V2.5 (b23)

### Version 0.6.0

- Update for 7D2D V2.0 (b295)

### Version 0.5.1

- Recompile for 7D2D V1.2 stable

### Version 0.5.0

- First compatibility with V1.0 (exp)
- Verified compatibility with V1 stable (b333)

### Version 0.4.0

- Update compatibility for 7D2D A21.0(b324)

### Version 0.2.1

- Add item action to deploy parachute
- Improve undead legacy compatibility

### Version 0.2.0

- Fix multi-player support
- Change key to `left ctrl`
- Show message a bit later

### Version 0.1.0

- Initial work in progress version

[1]: https://github.com/OCB7D2D/OcbParachute
[2]: https://github.com/OCB7D2D/OcbParachute/releases
[3]: https://github.com/OCB7D2D/OcbParachute/actions/workflows/ci.yml
[4]: https://github.com/OCB7D2D/OcbParachute/actions/workflows/ci.yml/badge.svg
[5]: https://www.nexusmods.com/7daystodie/mods/2280
