# Car Hustle

**Game design document · Mobile endless driving game**

A lone getaway car speeds down a three-lane city street with a police cruiser in pursuit. A delivery van looms ahead. The car swerves into the next lane, then cuts back across the road to slip past two more. The goal is to drive as far as possible before the police catch up.

## A run

1. Start in the center lane. The car accelerates automatically. Flashing lights and a short siren establish the pursuit as the player takes control.
2. Read the traffic and change lanes to keep moving. Trails of coins mark possible routes, with occasional gems on harder paths.
3. On capture, show distance in meters, personal best and treasure collected. One tap starts a fresh pursuit.

## Controls

Play in portrait with one thumb. Each swipe triggers one action. The same car is visible throughout the run.

| Input | Action | What the player sees |
| --- | --- | --- |
| Swipe left or right | Move one lane, up to the road edge. | The tires cross the lane marking and settle in the chosen lane. |

Changing lanes is the only way past an obstacle. The car steers and leans into each change. That motion is cosmetic, so the collision volume stays put on the car. Tune the lane change duration and swipe distance on a phone.

## Street obstacles and route choices

| Obstacle | Intended response | Approach cue |
| --- | --- | --- |
| Traffic: a car, van, truck or bus | Change lanes. | A solid vehicle fills the lane. |

Traffic uses every Toon City vehicle except the getaway car's model and the police car, so the pursuing cruiser is the only police car on the road.

Every row of obstacles leaves at least one lane open. Introduce single blocked lanes first. Later rows block two lanes, and some sequences ask the player to cross the whole road. A gem can reward the harder line while an easier route stays open.

## Endless street and curved horizon

Build on the existing endless street. At runtime it generates the road, the roadside scenery and the traffic independently on a three-lane asphalt road, opens each run with a short clear stretch and recycles pieces behind the camera. Use the existing traffic and market props to vary the city blocks. Reset obstacles and pickups when they return to play. The road, scenery and traffic should stay visible until both cars have passed out of view of that stretch.

Traffic is planned in time, so its spacing grows with forward speed. Every new encounter must leave a route from wherever the player can be after the preceding one. Account for the time to recognize the obstacle and cross as many lanes as it takes to reach an open one. Verify this at the fastest speeds using the getaway car's actual dimensions.

Keep the road level beneath the tires. In the distance the asphalt rolls over a gentle crest, as if the city sits on a large sphere, and the lane markings sweep slightly left. Apply the same visible bend to the road, buildings, vehicles, obstacles and collectibles. Keep movement and collisions on the straight, flat gameplay road, with a level camera and upright HUD. At top speed, the crest should reveal which lanes are blocked in time to act.

## Police pursuit and capture

The pursuer drives a police cruiser. Its roof lights and siren identify it even when only part of its hood appears at the bottom of the screen. Keep all three lanes readable when the cruiser closes in.

**Proposed capture rules.** Clipping the side of traffic costs the player their lead. With the cruiser close behind, a second scrape lets it catch up. A clean stretch opens the gap again. A direct hit stops the getaway car and brings the pursuit to an end from either distance. Tune the recovery distance and make the change in pursuit distance visible with the sound muted.

## Rewards and presentation

Distance in meters is the score. Coins trace routes and gems reward optional risks. As a progression proposal, collected treasure could unlock a paint color for the same car. Steering is available from the first run.

Use a playful low-poly cartoon style, with a distinct paint color for the getaway car, a roof light bar for the police cruiser and quieter colors for ordinary traffic. Toon City provides the street setting. Frame the car from slightly above and behind so the player can see the next obstacle over its roof. Use the car's body lean to sell each lane change, and lights paired with the siren for pursuit pressure.

## First playable and playtest

The target is one playable getaway car on the existing endless street, a pursuing cruiser, lane-blocking traffic, collectible routes, capture and immediate retry.

| Playtest question | Evidence to look for |
| --- | --- |
| Can players read the blocked lanes? | After the opening, they pick an open lane and reach it before the traffic arrives. |
| Do lane changes feel responsive? | Each swipe moves the car one lane at once, and quick opposite swipes flow together. |
| Is the harder line worth choosing? | With an easier route open, players sometimes take the harder one for the gem. |
| Does the road hold up at speed? | Across many recycled road tiles, joins line up, props appear beyond the crest, and a reachable route remains visible. |
| Does the pursuit read without audio? | Players recognize when the cruiser gains ground and understand what caused a capture. |
| Does retry reset the run? | After a crash the car starts again in the center lane, with the initial police gap and a fresh distance counter. |
