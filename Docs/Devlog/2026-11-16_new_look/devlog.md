# Devlog: Descenso al Infierno no longer looks like a prototype

![The table during the Mage's turn](img/01_table.png)

For months the game was a board of flat colours: grey slots, a red slab for the boss and effects made of circles. It worked, but it said nothing. This update redoes everything you see during a match. (The game is in Spanish, so the screenshots are too.)

## The idea

I wanted two things at once: the ink-and-flat-tone drawing of *Castlevania: Belmont's Curse*, and a first level that wasn't the usual red hell. The first circle of the descent is a teal abyss: a platform floating over a sea of mist, surrounded by ruins. Red is reserved for the Judge.

## The table

The platform is now a carved slab, with a seal in the centre, runes, channels of cyan light and a rim with gold studs. The slots are carved recesses with golden corner brackets; when one becomes special, its inlay lights up in the colour of its effect. The Judge finally has an altar: a crimson carpet with his emblem, the sword-and-scales, flanked by two red braziers.

All of those textures are painted by code. I wrote a small "painter" that draws with an ink line of uneven width and stepped tones, and repaints a texture in about a second. That let me try dozens of versions of the slab in one afternoon.

## The abyss

![The platform seen from the side, with the ruins around it](img/02_abyss.png)

Around the platform there is a broken tower, a bridge that ends in the void, a colonnade, pointed arches, floating rocks with crystals and chains hanging from the rim. They are simple 3D pieces with flat faces, lit in three bands and outlined in ink on screen.

The table camera looks downwards, so the level's "sky" is really the pit. It took me a couple of failed attempts to understand that: a flat backdrop behind the board never matched the perspective.

## The effects

![The Mage's arcane fire hitting the Judge](img/03_mage_fire.png)

This was the hardest part, and the one I redid the most. The earlier versions were loose shapes and rings, and it showed. What changed:

- **Every effect has several layers**: glow, smoke, the main shape, a two-frame white flash, chunks with weight, sparks and embers.
- **Nothing fades out**: shapes erode from the edges, with a crisp outline down to the last frame, as in hand-drawn animation.
- **Every attack is made of something**: the Mage sets his target alight with arcane fire, the Golem lands a slash that sheds splinters, and healing rises as leaves and crosses of light.
- **The Judge passes sentence**: a crimson sword falls and plants itself in the card, and blood sprays in the direction of the blow.
- **No rings or circles**: they were what gave the prototype away most.

![The Judge's verdict landing on the Hanged Man](img/04_judge_verdict.png)

### One big flame, not many small ones

My first fire was a row of little tongues, and it looked like decoration. The fire in the reference is one large flame with a body: a wide base, a few pointed peaks and lighter tones inside that burn too. So I wrote a shader that draws exactly that on a single quad. It sways, rising noise tears the top into peaks and, when the flame dies, it comes apart in shreds.

![Frames of the flame: burning above, dying below](img/05_flame_frames.png)

The same flame, in different colours, burns in the braziers, in the Mage's hit and in the Judge's blow.

### An effect needs a reason

At one point the card whose turn it was stood in flames. Why? Nothing was burning; I had put fire there because fire looks good. Now the turn is marked by a frame of light lying on the table around the card, and fire only appears where something is on fire. It's a rule I wish I had started with.

![A healing slot restoring the Hanged Man](img/07_heal.png)

## The card, up close

![The panel that opens when you pick a card's action](img/06_card_panel.png)

Clicking your card to choose its action now shows the card itself: its frame, the character's illustration and the ability underneath, with the actions on the right.

## Under the hood

I took the chance to change how the game is built. Before, the interface and the effects were assembled from code, so any tweak meant changing a number and recompiling. Now the panels, the effects and the scenery are prefabs and materials that I edit in Unity's Inspector and see straight away. Not everything has moved yet: the dice, the screen vignettes and the camera shake are still driven by code.

## What's left

- Watching the effects in motion at leisure and tuning their rhythm; so far I have mostly reviewed them frame by frame.
- The main menu, which keeps its previous look.
- The dice, which still look the way they did.
- Balancing the scenery: the left side is busier than the right.

If you try the build, tell me which effect reads worst to you. That's the one I'll fix first.
