# Changelog

## 0.10.4

- Stacking does a little less work each time the game looks for a stack to put an item on. The game does that a lot, for example while your robots plan what to carry.

## 0.10.3

- Now in Spanish too. This is a machine translation. For Spanish you need Exiled's Toolkit 0.53.1 or later.

## 0.10.2

- Made for Survival Log 1.3.26018.
- Fixed: after the 1.3.26018 game update, items you put in a bag or storage didn't join the stacks already there until you pressed Auto Organize.
- Fixed: with MixedStacks on, the food your home starts with never stacked with the same food you bought later.
- Fixed: with MixedStacks on, food that lasts months, like cans and chocolate, could refuse to stack in places where it hardly spoils, like a closed cold storage.
- Changed: the MixedStacks setting now says that stacks already in your bag or a storage join when you press Auto Organize there or drag one onto the other.
- Changed: Stacking now finds the item you're moving without using the numbers the game gives its code. Those numbers changed in three game updates and broke stacking each time.

## 0.10.0

- Made for Survival Log 1.3.25706.
- Added: a MixedStacks setting under Freshness that lets food with different freshness share a stack. Pick Longest, Average or Shortest to choose how much time the whole stack has left after they join. It's off by default, because with Longest or Average a stack you keep adding fresh food to never spoils. Meds and Rotten Meat Strips that spoil work the same way. You still need to raise the Food, Drug, Throwable or Global stack limit.

## 0.9.0

- Made for Survival Log 1.3.25706.
- Changed: the panel that asks how many to split has a new look.
- Added: the panel shows the item's picture and name, how many you have, and how many stay in the stack.
- Added: - and + buttons to change the number one at a time.

## 0.8.23

- Made for Survival Log 1.3.25706.
- Fixed: the 1.3.25706 game update broke part of how the mod checks for room in a storage. It works again.
- Changed: items that never spoil now merge with ones you found on the map when you organize a bag or split a stack. The game does this now too.

## 0.8.22

- Made for Survival Log 1.2.25264.
- Fixed: with AetherStorage installed, dragging a stack onto another one in the trade window could fail to merge them.
- AetherStorage swaps the game's bag and trade screens for its own copies and changes their file names. It shouldn't do that. Mods often find a screen by its file name, so renaming it can break any mod that works with that screen. The rename wasn't needed either, because AetherStorage's copy of the shop screen keeps its name. Stacking now finds these screens even when they have been renamed, as long as you have Exiled's Toolkit 0.50.2 or later.

## 0.8.21

- Made for Survival Log 1.2.25264.
- Fixed: if the mod hit an error while the "Split stack" panel was open, the game could stop taking your keys and clicks until you quit. Now Esc still closes the panel, and the panel still closes on its own after 2 minutes.

## 0.8.20

- Made for Survival Log 1.2.25264.
- Changed: crafting now leaves the materials to the game, which counts every item in a stack and takes only what the recipe needs. Before, the mod put them on the bench one per slot, and a big recipe could run out of room.
- Changed: at the crafting table, a right-click, a Shift+click or a drag puts one item on the bench.
- Changed: the recipe list counts locked stacks again, because the game does. Crafting still never takes from them.
- Changed: animals that leave a carcass with several uses no longer stack.
- Fixed: putting a robot module in a robot, a game cart in the TV or an item in the compressor used up the whole stack. Now it takes one.
- Fixed: a Shift or Ctrl drop onto a matching stack in a station window could split twice.
- Fixed: after you lowered a limit back to 1 during a game, a stack left over from before could be eaten for free.
- Fixed: a carcass on the ground couldn't be cut up while Food stacked above 1.
- Fixed: when a rotten stack turned into a pile of fertilizer over the limit, the pile could be used for free. Now each use takes one.
- Fixed: a stack of food composted in an upgraded bin could make a pile of fertilizer over its limit, and loading the save could drop part of it on the ground. This is fixed while `Fertilizer` and `Global` are 0. If your fertilizer limit is lower than your food limit, a big pile is still split when you load.
- Fixed: putting the same item in the compressor twice made one stack, and the compressor counted it as one item.
- Fixed: a Ctrl+Shift drop onto an offered stack in the trade window didn't update the offer.
- Fixed: when one item from a locked stack goes into a station, the rest stays locked.
- Fixed: an item added to the crafting table during a craft could join a stack there, and the craft could then make nothing or use up the added item too.
- Fixed: after you loaded a save, a stack above its limit could be used for free for up to 5 seconds.
- Fixed: two quick splits in the trade window could lose track of the first one.

## 0.8.19

- Made for Survival Log 1.2.24806.
- The Korean, Japanese, Russian and French translations now come with this mod. Before, they came with Exiled's Toolkit. Get Exiled's Toolkit 0.47.0 or later with this version.

## 0.8.18

- Made for Survival Log 1.2.24806.
- Fixed: clicking a recipe at the crafting table could fail to take materials from your storage. It happened when the recipe needed part of a stack the game makes, together with an item that only stacks because of this mod.
- Fixed: the recipe list could count a locked stack as materials you can use. Crafting leaves locked stacks alone, so now the list does too.

## 0.8.17

- Fixed: splitting a stack into a new stack, or moving part of one into a station, still failed on 1.2.24510 in 0.8.16.

## 0.8.16

- Made for Survival Log 1.2.24510.
- Fixed: on 1.2.24510, moving part of a stack into a station or splitting it into a new stack did nothing. The game update changed how items get added.

## 0.8.15

- Made for Survival Log 1.2.24330.
- New MergeStacks setting under Organize. Turn it off and Auto Organize only sorts, without joining stacks.
- Auto Organize now waits one frame after joining stacks before it sorts, so the sort always sees the joined stacks.

## 0.8.14

- Auto Organize now merges stacks of the same item. After you raise a stack limit, press it and the small stacks left over from the old limit join up to the new one. Locked stacks are left alone, and items in different condition stay apart.
- Made for Survival Log 1.2.24330.

## 0.8.13

- Made for Survival Log 1.2.24330.
- New UninstallPrep setting under Uninstall. Turn it on before you remove the mod, then save and load that save, and the game splits your big stacks while you can still put the extra away.
- The Pets and Feed stack size settings now name the items they hold and show the game's limit.
- Fixed: when you baited traps from a stack, the rest of the stack never ran out after the first two baits. Each bait now uses up one item.
- Fixed: after one drink at the bar counter, the rest of a stack of that ingredient stopped counting.
- Moving a stack into the bar counter now puts in one item, like moving one into a cooking station. Each item gets its own slot, so the bar counts every one.
- Loading a save now fixes bait stacks that never ran out and drink ingredient stacks the bar counter stopped counting.

## 0.8.12

- Waterlogged and dry items no longer share a stack.
- The game now splits every stack over its limit when you load a save. The mod sets its limits before the save loads, so your stacks stay whole.
- Removing the mod or lowering a limit now splits the bigger stacks the next time you load a save. What doesn't fit is dropped on the ground.
- The shredder now takes one item off a stack per shred without the mod, so the mod leaves that to the game.
- Made for Survival Log 1.2.24311.

## 0.8.11

- The crafting table's fill no longer takes single items off a stack you locked.
- Made for Survival Log 1.1.22650.

## 0.8.10

- Small speed up: the mod reads the time and the frame in a cheaper way.
- Made for Survival Log 1.1.21671.

## 0.8.9

- Fixed: the crafting table said you didn't have enough materials when they were in stacks left over from a higher stack limit. Lowering a limit, or setting it back to `0`, leaves those stacks as they are, and the crafting table and Crafting Hub couldn't use them. The mod now takes single items off them again.
- Fixed: a stack left over from a higher stack limit went into a cooking or crafting station whole. It now goes in one item at a time, like every other stack the mod made.
- Made for Survival Log 1.1.21671.

## 0.8.8

- New `[StackLimits] Global` setting sets one stack size for food, meds, household items, materials, seeds, fertilizer, fuel, plants, throwables and renovation materials at once. A category you set on its own keeps its own number. It starts at `0`, so your stacks don't change until you set it.
- Made for Survival Log 1.1.21671.

## 0.8.7

- Stack limits are now written once after the game starts, and again when you change one. Before, the mod checked a few items every five seconds the whole time you played.
- Made for Survival Log 1.1.21271.

## 0.8.6

- Clearer wording in the settings and in the messages a split shows.
- Made for Survival Log 1.1.20719.

## 0.8.5

- Now needs Exiled's Toolkit 0.20.0 or newer.
- Made for Survival Log 1.1.20719.

## 0.8.4

- A new install now keeps the game's stack limits until you set your own. Every `[StackLimits]` setting defaults to `0`. Each setting suggests a number, such as 99 for materials and seeds or 20 for food, which were the old defaults. Settings you already saved are kept.
- Made for Survival Log 1.1.20719.

## 0.8.3

- Now uses Exiled's Toolkit for its shared parts, so it needs Exiled's Toolkit 0.19.0 or newer.
- Made for Survival Log 1.1.20719.

## 0.8.2

- Fixed for the 1.1.20719 game update: the cooking screen counts every item in a stack again when it works out which dishes you can make.
- Made for Survival Log 1.1.20719.

## 0.8.1

- **Warning:** needs Exiled's Toolkit 0.11.0 or newer. Update the Toolkit first.
- Stacking's short messages now show as Exiled's Toolkit toasts, so they appear beside the game's HUD and in the Notifications history.
- Made for Survival Log 1.1.20151.

## 0.8.0

- New: `UiScale` under Interface sets the size of Stacking's windows by itself, from 75% to 200%, separate from Exiled's Toolkit's UI size. At 0, the default, they follow the Toolkit's size. Needs Exiled's Toolkit 0.11.0 or newer.
- Made for Survival Log 1.1.19611.

## 0.7.11

- Fixed: a stutter the first time in a session that you pick a recipe at the crafting table.
- Fixed: shorter stutters when the crafting table checks or fills recipes from storages that hold many items.
- Made for Survival Log 1.1.19611.

## 0.7.10

- The panel that asks how many to split, and the mod's short messages, can be drawn bigger or smaller with the UI size setting of Exiled's Toolkit 0.10.0 or newer. A change shows at once.
- Made for Survival Log 1.1.19611.

## 0.7.9

- Fixed: a stutter when you pick a recipe at the crafting table and the mod takes single items off stacks for it.
- Fixed: a stutter when the mod moves items into or out of a crafting or cooking station while its screen is open.
- Fixed: short stutters while the mod writes its log file.
- Made for Survival Log 1.1.19611.

## 0.7.8

- Fixed: a stutter when the crafting table's recipe list updates while stacks of the same item sit in its storages.
- Fixed: a stutter when a save loads, while the mod sets the stack limits.
- Fixed: the mod did extra work in the game's menus every 3 seconds, even when nothing had changed.
- Made for Survival Log 1.1.19611.

## 0.7.7

- Fixed: a short stutter every 5 seconds. The mod now checks the item table only when the game loads it again or a stack limit changes.
- Made for Survival Log 1.1.19611.

## 0.7.6

- With the refrigerated backpack upgrade, harvested crops and other food that join a stack in the backpack keep their full shelf life instead of losing part of it.
- Made for Survival Log 1.1.19611.

## 0.7.5

- Fixed: at the crafting table, a recipe you can only make by taking single items off stacks shows as ready again.
- Made for Survival Log 1.1.19611.

## 0.7.4

- After a game update, Mod Manager can tell you if this mod may need an update.
- Made for Survival Log 1.1.19131.

## 0.7.3

- Fixed: in the merchant's trade window, dropping a stack on a stack of the same item did not join them, in your bag or on the drone. An offer that gains or loses items now updates to the new amount.

## 0.7.2

- A quick-move click on a stack in a material rack or a storage tab of the shredder, compressor or dye vat window now puts in one item and leaves the rest of the stack where it was.
- In the merchant's trade window, a right-click or Shift left-click on a stack on your side offers one item, from a material rack too. Another click adds one more to that offer. The highlight key still offers every stack of the kind.
- Shift, Ctrl and Ctrl+Shift drags split inside the drone and inside your bag in the trade window, and the split part lands where you dropped it.
- You can now split a stack out of a material rack or inside one. Splitting into a rack from somewhere else is still refused.
- Fixed: a split drag from the drone to your bag moved the whole stack, or did not land where it was dropped.

## 0.7.1

- You can now take part of an offer back in the trade window. Drag a stack from the drone to your bag, or right-click it on the drone, with Shift (half), Ctrl (one) or Ctrl+Shift (choose how many). Those items go back to your bag, and the rest stays offered.

## 0.7.0

- You can now offer part of a stack in the merchant's trade window. Drag a stack from your bag onto the drone, or right-click it, with Shift (half), Ctrl (one) or Ctrl+Shift (choose how many). The rest stays in your bag. An offer the merchant refuses goes back on its stack.
- Fixed: the Ctrl+Shift panel moved nothing when Split or Enter was pressed.

## 0.6.0

- Mod Manager's Mods screen links to this changelog.
- Stack limits changed on the Mod Manager's Mods screen take effect within a few seconds. A category turned down or off gives its items the game's limit again. Cooking and splitting still need a game restart.
- Mod Manager's Mods screen shows the mod's name, description, category and links.
- Exiled's Toolkit 0.4.0 or newer is optional. With it, settings you change on the Mods screen take effect right away. Without it, they take effect the next time you start the game.

## 0.5.0

- Dropping a stack on a stack of the same item joins them into one stack, as far as the stack limit allows, and the rest stays where it was. Before, the game only swapped the two. Dropping a stack on anything else works as before.
- Shift, Ctrl and Ctrl+Shift drags split a stack while a crafting table, cooking bench, compressor, dye station or drone hub is open. Those windows moved the whole stack before.
- Storage Hub's Home tab takes one item per click from a stack, because other mods can now move one item off a stack.

## 0.4.9

- The crafting table's recipe list updates faster when your storages hold a lot of items.

## 0.4.8

- Reusable materials, such as Electrical Wire, Integrated Circuits, Iron Rods and sheet metal, now stack.
- Reusable items you use directly, such as dyes, the comb and dumbbells, keep the game's limit, because the game takes one from a stack each time you use one.
- Items that never spoil stack whether you found them on the map or made or bought them.

## 0.4.7

- Items that never spoil, such as diesel, gas canisters and materials, stack no matter when you picked them up. Before, only seeds did, so these items started a new stack for every pickup and Auto Organize could not merge them.

## 0.4.6

- First release.
- Bigger stacks for each item category, with fresh food kept apart from old food.
- Cooking and crafting count every item in a stack.
- Cooking stations no longer take whole stacks.
- Split stacks with Shift, Ctrl or a panel that asks how many.
