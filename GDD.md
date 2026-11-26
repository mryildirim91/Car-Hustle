# Car Hustle

**Game design document · Mobile endless driving game**

A lone getaway car speeds down a three-lane city street with a police cruiser in pursuit. A crate tumbles into view. The car hops over it, lands, then changes lanes to pass a delivery van. Ahead, a garage shutter leaves just enough room for the car to slip underneath if the player shrinks it. The goal is to drive as far as possible before the police catch up.

## A run

1. Start in the center lane at normal size. The car accelerates automatically. Flashing lights and a short siren establish the pursuit as the player takes control.
2. Read the traffic, pick a lane and time jumps or shrinking to keep moving. Trails of coins mark possible routes, with occasional gems on harder paths.
3. On capture, show distance in meters, personal best and treasure collected. One tap starts a fresh pursuit at normal size.

## Controls and clearance

Play in portrait with one thumb. Each swipe triggers one action. The same car is visible throughout the run.

| Input | Action | What the player sees |
| --- | --- | --- |
| Swipe left or right | Move one lane, up to the road edge. Steering remains available during a jump or while small. | The tires cross the lane marking and settle in the chosen lane. |
| Swipe up while driving at normal size | Jump over a low obstacle on a short, predictable arc and land automatically. | The suspension compresses, all four wheels lift off the asphalt, then touch down. |
| Swipe down on the ground at normal size | Uniformly shrink the car for a short stretch while maintaining forward speed. | The body and wheels become smaller together, with the tires still touching the road. |

Keep the chase camera at its usual distance when the car shrinks so the change in scale is obvious. The collision volume should match the car the player sees throughout the maneuver. When the shrink distance expires, restore full size as soon as there is room above the car. In the first playable, teach the player to land before entering a low passage. Tune jump height, jump distance, shrink scale and shrink distance on a phone.

## Street obstacles and route choices

| Obstacle | Intended response | Approach cue |
| --- | --- | --- |
| Low crate or fallen barrier | Jump over it or change lanes. | A low silhouette with visible road beyond it. |
| Another car or delivery van | Change lanes. | A tall, solid rear panel blocks the lane even when the player is small. |
| Partially lowered garage shutter | Shrink and drive underneath, or change lanes. | The lower edge and a strip of daylight show the opening at road level. |

Introduce each obstacle separately. Later, place a shutter in the center lane with a gem visible beyond it and leave the adjacent lane open. The player can take the easy route or commit to shrinking. For a combined encounter, place a crate before the shutter and leave enough road to land and enter the opening at the current speed.

## Endless street and curved horizon

Build on the existing endless street. It assembles modular sections at runtime on a three-lane asphalt road, introduces encounters through opening sections and recycles pieces behind the camera. Use the existing traffic and market props to vary the city blocks. Reset obstacles and pickups when a section returns to play. Sections should stay visible until both cars have passed out of view of that stretch.

As forward speed builds, every join must leave at least one route reachable from the preceding encounter. Account for the time to recognize the obstacle, cross a lane, land a jump or clear a shutter. Verify the opening sections and the fastest combinations using the getaway car's actual dimensions.

Keep the road level beneath the tires. In the distance the asphalt rolls over a gentle crest, as if the city sits on a large sphere, and the lane markings sweep slightly left. Apply the same visible bend to the road, buildings, vehicles, obstacles and collectibles. Keep movement and collisions on the straight, flat gameplay road, with a level camera and upright HUD. At top speed, the crest should reveal the difference between a jumpable crate and a lane-blocking car in time to act.

## Police pursuit and capture

The pursuer drives a full-size police cruiser. Its roof lights and siren identify it even when only part of its hood appears at the bottom of the screen. Keep all three lanes readable when the cruiser closes in.

**Proposed capture rules.** Clipping the side of traffic costs the player their lead. With the cruiser close behind, a second scrape lets it catch up. A clean stretch opens the gap again. A direct hit stops the getaway car and brings the pursuit to an end from either distance. Tune the recovery distance and make the change in pursuit distance visible with the sound muted.

## Rewards and presentation

Distance in meters is the score. Coins trace routes and gems reward optional risks. As a progression proposal, collected treasure could unlock a paint color for the same car. The jump, steering and shrink actions are available from the first run.

Use a playful low-poly cartoon style, with a distinct paint color for the getaway car, a roof light bar for the police cruiser and quieter colors for ordinary traffic. Toon City provides the street setting. Frame the car from slightly above and behind so the player can see the next obstacle over its roof. Use a suspension bounce and landing sound for the jump, a quick change in engine pitch for shrinking, and lights paired with the siren for pursuit pressure.

## First playable and playtest

The target is one playable getaway car on the existing endless street, a pursuing cruiser, three obstacle types, collectible routes, capture and immediate retry.

| Playtest question | Evidence to look for |
| --- | --- |
| Can players read the three obstacle types? | After one introduction to each, they can tell when to jump, change lane or shrink before the obstacle reaches the car. |
| Does shrinking feel fair? | The tires stay grounded, the small car clears a visible gap, and full size returns cleanly beyond the shutter. |
| Is shrinking worth choosing? | With the neighboring lane open, players sometimes take the low passage for the gem. |
| Does the road hold up at speed? | Across several recycled sections, joins line up, props appear beyond the crest, and a reachable route remains visible. |
| Does the pursuit read without audio? | Players recognize when the cruiser gains ground and understand what caused a capture. |
| Does retry reset the run? | After a crash the car starts again at normal size in the center lane, with the initial police gap and a fresh distance counter. |
