# Cooking Train

A co-op roguelike for 1 to 4 players about running a soup train across a frozen Europe after WW2. Keep the engine fed, cook as many meals as you can, and hope it is enough: nobody knows how many people are waiting at the next stop.

![The train in the snow](docs/screenshots/train.png)

| | |
|---|---|
| ![The kitchen carriage](docs/screenshots/kitchen.png) | ![Chopping on the board](docs/screenshots/chopping.png) |
| ![The engine cab](docs/screenshots/engine.png) | ![A sleeping compartment with a tea table](docs/screenshots/compartment.png) |
| ![People queueing for food](docs/screenshots/station.png) | ![Freezing outside](docs/screenshots/cold.png) |

## The game

- **Three carriages:** an armoured engine, a galley, and a sleeper with the pantry. When the whole crew sleeps, time skips ahead.
- **Cooking by hand:** slide the knife to the mark, knead in rhythm, stir the soup, flip the meat, turn the bread. How well you do it sets the quality of the meal.
- **Driving by hand:** shovel coal, rake the grate, feed the boiler water, vent the pressure, slow down for curves and brake for the platform.
- **The cold:** it is -38°C outside. At speed you have about ten seconds between carriages before it starts to kill you.
- **Attacks:** dive bombers, tanks and ambushes, answered with a roof gun, rifles and Panzerfausts.
- **Runs:** six legs from Warsaw to Marseille. Pick 1 of 3 upgrades after each stop, and spend food coupons on permanent skills between runs.

## Play it

**Windows:** download the zip from [Releases](https://github.com/IvoChanev/cooking-train/releases), unpack it and start `CookingTrain.exe`. Windows may warn that the publisher is unknown, because the game is not signed.

**From source:** you need [Unity 6000.3.3f1](https://unity.com/releases/editor/archive).

1. Clone this repository and open the folder in Unity Hub.
2. Choose **Cooking Train > Open Game Scene** and press Play.
3. To make your own build, choose **Cooking Train > Build Windows Game**.

One player chooses **Host a train** and gets a train code. The others choose **Join a train** and type it, from any network. There are no ports to open and no accounts to make. Everyone needs the same version.

If you build your own copy, link it to your own Unity Cloud project (**Edit > Project Settings > Services**), because the codes come from Unity Relay.

Controls and recipes are in [HOW TO PLAY](<Assets/CookingTrain/HOW TO PLAY.md>).

## Status

Version 0.3 adds online play with a train code and makes sure nobody gets stuck on the furniture. It passes automated runs with up to four players through the online service, but difficulty has not been balanced through real play yet.

## Online play and privacy

Online trains use Unity Relay. The game signs in to Unity without a name or an email, and Unity handles the connection data. **Ride alone** does not go online.

## Credits

Models and textures are made from free scans by the artists of [Poly Haven](https://polyhaven.com) and people from [MakeHuman](https://static.makehumancommunity.org), all CC0. The full list, with photographs and fonts, is in [CREDITS](Assets/CookingTrain/CREDITS.md).
