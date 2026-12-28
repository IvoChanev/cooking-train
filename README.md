# Cooking Train

A co-op roguelike for 1 to 4 players about running a soup train across a frozen Europe after WW2. Keep the engine fed, cook as many meals as you can, and hope it is enough: nobody knows how many people are waiting at the next stop.

![The kitchen carriage](docs/screenshots/kitchen.png)

| | |
|---|---|
| ![The train at night](docs/screenshots/menu.png) | ![The engine](docs/screenshots/engine.png) |
| ![Outside the train](docs/screenshots/outside.png) | ![People queueing for food](docs/screenshots/station.png) |

## The game

- **Three carriages:** engine, kitchen, and a pantry with bunks. When the whole crew sleeps, time skips ahead.
- **The cold:** it is -38°C outside, and you cross it every time you change carriage.
- **The engine:** shovel coal, watch the pressure, vent it before it bursts.
- **Attacks:** dive bombers, tanks and ambushes, answered with a roof gun, rifles and Panzerfausts.
- **Runs:** six legs from Warsaw to Marseille. Pick 1 of 3 upgrades after each stop, and spend ration stamps on permanent skills between runs.

## Play it

You need [Unity 6000.3.3f1](https://unity.com/releases/editor/archive).

1. Clone this repository and open the folder in Unity Hub.
2. Choose **Cooking Train > Open Game Scene** and press Play.
3. To play with friends, choose **Cooking Train > Build Windows Game** and share the `Builds/CookingTrain` folder.

One player hosts and the others join by address. This works directly on a home network. Over the internet, the host forwards UDP port 7777 or everyone joins the same VPN.

Controls and recipes are in [HOW TO PLAY](<Assets/CookingTrain/HOW TO PLAY.md>).

## Status

Version 0.1 is a first playable version. It passes automated runs with up to four players, but difficulty has not been balanced through real play yet.

## Credits

- Skyline photographs of Nuremberg: public domain, from Wikimedia Commons. File names are listed in [HOW TO PLAY](<Assets/CookingTrain/HOW TO PLAY.md>).
- Fonts: VT323 (SIL Open Font License) and Special Elite (Apache License).
- Networking: Unity Netcode for GameObjects.
