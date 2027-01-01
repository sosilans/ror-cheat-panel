## 1.2.2 (beta)
# Silans RoR Admin Panel 1.2.2 beta

## What's new

- **Clear interactables (Tools):** select categories and preview the number of objects before removing them: chests, shrines, shops/printers, barrels, broken drones/turrets, scrappers, ancient tombs and empty survivor pods. Teleporters/portals require two explicit checkboxes; deleting an idle teleporter removes the normal exit, so use World → Stages to continue. Active events, story exits, player bodies, loot and unrecognized objects are protected.
- **8 optional hotkeys (Panel → Hotkeys):** kill monsters, spawn selected NPC at aim, drop selected pickup at aim, advance teleporter (activation, charge, exit; defeat active boss first), toggle auto-spawn, toggle War, pod rain and aimed item rain. No default assignments; existing bindings are preserved. Duplicate assignments are rejected.
- **Spawn selection:** click an NPC or pickup card to select it (green outline); manual Spawn also selects it. Clear the selection with the dedicated button or an empty catalog slot. Aimed item rain can use a selected pickup or random items from enabled rarity filters; choose 1/5/12/20/40 items.
- **Pod rain (Chaos):** call 1/2/3/5 empty survivor pods with the original landing animation, no intentional damage. Default maximum of 20 active spawned pods, cycling out the oldest landed empty pods as new ones arrive. Disable the checkbox for unlimited spawns; enable it again to remove excess empty pods. Occupied and descending pods are protected. Improved landing search and clear limit feedback.
- Updated new UI labels and notifications in Russian, English and Spanish. Solo tested: all eight shortcuts, teleporter stage transition, selective cleanup, 40 pods → 20 on enabling the limit, then further cyclic replacement. Guest permissions/flight and multiplayer behavior remain experimental and require matching mod versions; full co-op testing is still pending.

## Что нового

- **Очистка объектов (Инструменты):** категории, предпросмотр, удаление выбранного; отдельные две галочки для телепортов/порталов. При удалении телепорта штатный выход исчезает: для перехода используй «Мир → Этапы». Активные события, сюжетные выходы, игроки, лут и неизвестные объекты защищены.
- **8 дополнительных биндов (Панель → Клавиши):** уничтожить монстров, спавн выбранного NPC и предмета по прицелу, управление телепортом (при живом боссе его нужно победить), пауза автоспавна, War, дождь капсул и дождь предметов. Изначально не назначены; конфликт клавиш блокируется.
- Выбор NPC/предмета зелёной рамкой; счётчик и настройка дождя предметов.
- **Дождь капсул (Хаос):** 1/2/3/5 капсул с оригинальной анимацией, лимит 20 с циклической заменой пустых; отключение лимита и автоматическая обрезка до 20 после включения. Занятые и летящие капсулы защищены.
- Проверены новые подписи RU/EN/ES и одиночные сценарии. Кооп, права гостя и Fly остаются экспериментальными.

Manual install: back up existing plugin and presets, close the game, extract the manual ZIP or use the Thunderstore package with BepInEx. Open with Insert or Ctrl+F10. Three editable example presets included: Bullshit, Deamn and NPC+. Website: https://ror-cheat-panel.netlify.app/ror/


# Changelog

## 1.2.1 (beta)

- Adjustable and persistent panel window; responsive catalog grids, collapsible NPC and preset editor sections.
- Cleaned up tooltips and added a mechanical button click sound.
- Added a Chaos toggle, global spawn presets, elite selection, and a No Spawns control.
- Added War with two armies, faction selection, separate loadouts, shared limits, and status.
- Unified Noclip/Godmode hotkey behavior and isolated per-player effect state. World effects are temporary; Tools supports persistent effects.
- Experimental guest permissions and Fly require the same installed mod version on both sides. Unmodded guests cannot use full local noclip; multiplayer behavior still needs follow-up testing.
- Version checking opens the website; no automatic installation or update.
- Bundled three editable example loadout presets: bullshit, deamn and [NPC] npc+.
