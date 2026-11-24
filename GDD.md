# Zoo Escape

**Game design document · Concept and first playable**

Zoo Escape is a mobile endless runner about an escaped zoo animal that changes species mid-stride. An elephant charges down a three-lane city street with zookeepers running after it. A swipe up turns the elephant into a parrot that clears a toppled fruit stand. It touches down on four feet, then becomes a penguin to slide under a delivery gate. The player's goal is to keep the escape going, collect treasure along the way and unlock new animals across runs.

## Design commitments

The game uses a three-lane asphalt road, automatic forward movement, swipe controls and an on-foot chase. The road is generated continuously at runtime. In the distance, the street rounds away over the horizon and curves gently to the left. Running, clearing an obstacle and passing under one each have a distinct animal form. The visual style is low-poly cartoon comedy. Players start with a small selection of animals and earn more through play.

The sections below give these commitments a playable first draft. The starter trio, midair dive, capture rules and unlock method are prototype proposals. Their final tuning depends on phone playtests.

## A run

1. Pick a ground animal, a bird and a sliding animal from the collection. On the first run, the starter trio is already selected.
2. The zoo gate swings open. A keeper spots the escaping animal and gives chase on foot. Control begins as the animal reaches the asphalt.
3. Read the next obstacle, pick a lane and decide whether to take an easy opening or follow a more valuable trail of collectibles. Forward speed builds as the escape continues.
4. When a keeper catches the animal, show distance, personal best, treasure collected and progress toward the next animal. One tap starts another run with the same trio.

## Controls and transformations

The proposed layout is portrait, with a camera behind and slightly above the animal. All four gestures work with one thumb anywhere in the play area.

| Gesture | Action | What the player should see |
| --- | --- | --- |
| Swipe left or right | Move one lane in that direction, including while airborne or sliding. | The animal moves across the lane marking. At the road edge it stays in the outer lane. |
| Swipe up from the ground | Become the selected bird and follow a short, predictable glide over a low obstacle. | Wings open on input. The bird descends automatically and becomes the selected ground animal on landing. |
| Swipe down from the ground | Become the selected sliding animal for a short, fixed distance at the current speed. | Its whole body drops below the opening. The ground animal returns at the end of the slide. |
| Swipe down during a glide | Dive early and enter a slide on touchdown. | The bird folds its wings, becomes the sliding animal at road level and carries its momentum under the next obstacle. |

Each transformation takes effect on the swipe. A wing-flap, a belly skid and a heavy footfall mark the three transitions without taking the camera off the road. Animals in the same role share clearance and timing. A player who unlocks a zebra can still clear a gap they learned as an elephant. Size each model on screen so that close calls look fair.

## Obstacles and route choices

| Street obstacle | Intended response | Visual cue |
| --- | --- | --- |
| Parked delivery van | Change lanes. | A tall, solid rear panel fills the blocked lane. |
| Toppled fruit stand | Fly over it or go around. | Its low outline leaves clear sky above the fruit. A rising arc of coins shows the glide. |
| Partially lowered gate | Slide underneath or go around. | Daylight and a low row of coins are visible beneath the crossbar. |

**Example encounter.** The left lane is open. In the center lane, a fruit stand has tipped over just before a shop awning. A trail of coins rises over the fruit and drops toward a gem beneath the awning. The player can move left and escape safely, or stay in the center, glide over the stand and dive early to reach the gem. From the approach, both the awning opening and the safe lane must be visible.

Teach the stand and the low gate separately before placing them together.

## Endless street generation

The road has no finish line. For the prototype, use **procedural assembly of modular street sections**. Build a small library of sections from the project's asphalt, shopfronts, vehicles and market props. Author the lane layout and obstacle spacing within each section. During a run, code chooses which compatible section comes next, aligns its three lanes with the current road and places it beyond the visible horizon. Once a section is behind the keeper and out of view, recycle it and reset its collectibles for a future stretch.

For example, the generator can follow the fruit stand with an open block early in a run. Later it can select the version with the awning and gem. Each join must preserve at least one route the player can reach from the previous encounter at the current speed. Allow time to land or finish a slide before the next required gesture. Vary the shopfronts and roadside props independently so a familiar obstacle can appear on a different-looking block.

## The on-foot chase

Several zookeepers can appear at the zoo gate. One lead keeper gives the player a consistent person to recognize during the run. The proposed chase has two distances:

- **Clear lead.** The animal has room to recover. A glancing collision, such as clipping the side of a van during a late lane change, causes a stumble and brings the keeper within reach.
- **Keeper within reach.** Footsteps grow louder and the keeper's cap and reaching hand enter the lower edge of the screen. A second stumble here ends the run. A clean stretch of running opens the gap again.

A direct hit against a solid obstacle stops the animal and lets the keeper catch up from either distance. At capture, the keeper skids to a halt and the animal glances back at them. Keep the beat short enough that a player trying to beat a personal best can restart immediately.

## Rewards and animal collection

Distance in meters is the score. Coins are the common collectible and help players read routes. Gems mark occasional harder paths. For the first playable, coins and gems add to the same persistent unlock total, with a gem worth several coins. The results screen shows how much closer that run brought the player to the next species, even after a short escape.

| Role | Proposed starter | Example unlock | Personality in motion |
| --- | --- | --- | --- |
| Ground runner | Elephant | Zebra | A heavy, bouncing stride gives way to a quick hoofbeat. |
| Gliding bird | Parrot | Eagle | Fast, colorful wingbeats give way to a broad wing silhouette. |
| Sliding animal | Penguin | Snake | A belly-first skid gives way to a low slither. |

The player can perform every core move from the first run. Each unlock changes one role in the trio, so a player can keep a favorite elephant while trying a new bird. Test one unlock before setting prices or designing a larger collection.

## Art, camera and sound

Use **Quirky Series – Animals Mega Pack Vol 1** for the animals and **Toon City** for the asphalt street, buildings and parked vehicles. The project already contains elephant, parrot and penguin models and animation files, city models and food props. Use pieces from **Low-Poly Mega Pack** to dress one market street. A few bananas spilling from a stand can explain an obstacle at a glance. Keep loose fruit at the base of the stand so it reads as part of the same obstacle.

Frame the road so all three lanes and the next obstacle remain visible behind the elephant and around the parrot's wings. Keep shopfronts quieter in color than the animals, collectibles and obstacle edges. Give the lead keeper a recognizable cap and uniform. A quick backward glance at the gate lets players see the animal's expression before the chase camera settles behind it.

### Curved-world view

From the portrait chase camera, the asphalt under the animal looks level. Farther ahead, the tops of distant vehicles appear over a gentle crest before their wheels come into view, as if the animal were running on the surface of a large sphere. For the slight left lean, start with the distant lane markings and curbs sweeping toward a vanishing point just left of center. Keep the camera level and the HUD upright.

One Unity approach to prototype is a camera-relative world-bending shader. Keep lane positions, movement, gravity and collisions on a flat road. Beyond the player's immediate area, progressively offset rendered geometry downward and slightly left with distance. Apply the same bend to the asphalt, lane markings, buildings, obstacles and pickups so that a coin trail still leads through the opening it marks. Tune the downward and sideways bends independently on a phone. At the highest playable speed, the player must see the opening and a reachable lane in time to act.

Use distinct sounds for coins, transformations and approaching footsteps. Pair each important sound with a visible cue so a muted phone still communicates the keeper's distance, the animal's form and the route ahead.

## First playable and playtest

Build one endlessly generated market street with the curved-world view, the starter trio, a running keeper, all three obstacle types and one optional glide-to-slide shortcut. Include capture, immediate retry, a personal best and one unlock that survives a restart. Use a simple stand-in for the keeper until the chase reads clearly at phone size.

| Playtest question | What to observe |
| --- | --- |
| Can a new player read the road? | After meeting each obstacle once, can they choose an appropriate gesture on its next appearance? |
| Does the street feel continuous? | Follow several recycled sections at speed. Check that lane markings meet, newly placed blocks stay out of sight and there is a playable route across each join. |
| Does the curved view preserve reaction time? | From each lane, check that the crest and leftward bend are visible and that the player can distinguish a low barrier from an overhead gate before committing to a swipe. |
| Does transforming change a decision? | After seeing the center-lane gem from the safe lane, does the player voluntarily attempt the glide and early dive on a later run? |
| Does capture feel fair? | Can the player identify what they hit and whether the keeper was within reach, including with sound muted? |
| Does the collection reward another run? | After unlocking the zebra, can the player equip it, recognize it in motion and complete a familiar route with the same timing? |

Tune glide length, slide distance, obstacle spacing and the keeper's recovery distance against these observations before adding more streets or species.
