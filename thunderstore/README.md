# Silans RoR Admin Panel 1.2.2 (beta)

Host/admin sandbox for Risk of Rain 2 in solo or private, consenting co-op. Press **Insert** or **Ctrl+F10**. Supports RU, EN, ES.

- Install via Thunderstore; BepInExPack dependency is installed automatically. For manual installation, download the ZIP from the website and extract to the game directory.
- Back up your own presets and plugin before updating. Three editable example presets are bundled (Bullshit, Deamn, NPC+).
- Guest permissions and guest Fly remain experimental; host and guest need the same version for delegated actions. No automatic updates.

## What's new in 1.2.2

- **Clear interactables (Tools):** select categories and preview the number of objects before removing them: chests, shrines, shops/printers, barrels, broken drones/turrets, scrappers, ancient tombs and empty survivor pods. Teleporters/portals require two explicit checkboxes; deleting an idle teleporter removes the normal exit, so use World → Stages to continue. Active events, story exits, player bodies, loot and unrecognized objects are protected.
- **8 optional hotkeys (Panel → Hotkeys):** kill monsters, spawn selected NPC at aim, drop selected pickup at aim, advance teleporter (activation, charge, exit; defeat active boss first), toggle auto-spawn, toggle War, pod rain and aimed item rain. No default assignments; existing bindings are preserved. Duplicate assignments are rejected.
- **Spawn selection:** click an NPC or pickup card to select it (green outline); manual Spawn also selects it. Clear the selection with the dedicated button or an empty catalog slot. Aimed item rain can use a selected pickup or random items from enabled rarity filters; choose 1/5/12/20/40 items.
- **Pod rain (Chaos):** call 1/2/3/5 empty survivor pods with the original landing animation, no intentional damage. Default maximum of 20 active spawned pods, cycling out the oldest landed empty pods as new ones arrive. Disable the checkbox for unlimited spawns; enable it again to remove excess empty pods. Occupied and descending pods are protected. Improved landing search and clear limit feedback.
- Updated new UI labels and notifications in Russian, English and Spanish. Solo tested: all eight shortcuts, teleporter stage transition, selective cleanup, 40 pods → 20 on enabling the limit, then further cyclic replacement. Guest permissions/flight and multiplayer behavior remain experimental and require matching mod versions; full co-op testing is still pending.


## Русский

- **Очистка объектов (Инструменты):** категории, предпросмотр, удаление выбранного; отдельные две галочки для телепортов/порталов. При удалении телепорта штатный выход исчезает: для перехода используй «Мир → Этапы». Активные события, сюжетные выходы, игроки, лут и неизвестные объекты защищены.
- **8 дополнительных биндов (Панель → Клавиши):** уничтожить монстров, спавн выбранного NPC и предмета по прицелу, управление телепортом (при живом боссе его нужно победить), пауза автоспавна, War, дождь капсул и дождь предметов. Изначально не назначены; конфликт клавиш блокируется.
- Выбор NPC/предмета зелёной рамкой; счётчик и настройка дождя предметов.
- **Дождь капсул (Хаос):** 1/2/3/5 капсул с оригинальной анимацией, лимит 20 с циклической заменой пустых; отключение лимита и автоматическая обрезка до 20 после включения. Занятые и летящие капсулы защищены.
- Проверены новые подписи RU/EN/ES и одиночные сценарии. Кооп, права гостя и Fly остаются экспериментальными.


Website: https://ror-cheat-panel.netlify.app/ror/
