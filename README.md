# Silans RoR Admin Panel

Current beta: [1.2.2](https://github.com/sosilans/ror-cheat-panel/releases/tag/v1.2.2)

## 1.2.2 beta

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


Панель для хоста в Risk of Rain 2 1.4.1 (Alloyed Collective). Открывается клавишами **Ctrl+F10** или **Insert**.

Последняя сборка и форма обратной связи лежат на сайте: **https://ror-cheat-panel.netlify.app**

Панельв этом репозитории обновляется вместе с сайтом. Когда панель меняется в рабочей копии, те же правки уходят сюда, а сборка на сайте соответствует этой версии. Сайт — место, где скачивать актуальный архив и писать, если что-то ведёт себя не так.

Почти все действия, кроме ачивок, работают только у хоста. В коопе мод нужен тому, кто создаёт игру.

## Что внутри

- Лут: предметы, снаряжение, пресеты
- Персонаж: скиллы, тела, ачивки
- Мир: этапы, артефакты, сложность, телепорт, игроки
- Инструменты: godmode, noclip, золото, лунные монеты, статы, призыв
- Спавн и хаос: мобы, дождь лута, камера
- Панель: язык (русский, английский, испанский), темы, хоткеи

В блоке «Враги» есть тот же выбор игроков, что и вверху страницы. Золото пишется выбранному игроку, а если никто не отмечен — вам. Рядом с «поддержите меня» кнопка сайта открывает https://ror-cheat-panel.netlify.app

## Установка

1. Скачайте архив с сайта: https://ror-cheat-panel.netlify.app
2. Откройте папку игры, где лежит `Risk of Rain 2.exe`.
3. Распакуйте архив в эту папку. Рядом с exe должны появиться `winhttp.dll`, `doorstop_config.ini` и папка `BepInEx`.
4. Если файлы уже есть, замените их.
5. Запустите игру и откройте панель: **Ctrl+F10** или **Insert**.

Если BepInEx уже установлен, достаточно скопировать `BepInEx\plugins\RoRCheatPanel` в свой `BepInEx\plugins`.

Хоткеи после первого запуска можно сменить в `BepInEx\config\com.rorcheatpanel.plugin.cfg`.

## Состав репозитория

- `_src` — основная панель
- `channel` — дополнение поверх панели: интерфейс, золото, сайт, список игроков и остальные правки
- `tests` — проверки канала
- `scripts/sync-github.ps1` — отправка текущей рабочей копии на GitHub

Основная DLL панели остаётся 3.6.3. Новые правки живут в `RoRCheatPanel.Channel.dll`. В окне панели отображается версия **1.2.2 beta**.

## Как репозиторий остаётся актуальным

После правок в этой папке скрипт `scripts/sync-github.ps1` коммитит изменения и пушит их в этот репозиторий. В Cursor тот же скрипт запускается в конце сессии агента, поэтому правки, сделанные вместе с агентом, тоже попадают на GitHub. Сайт https://ror-cheat-panel.netlify.app обновляется вместе с этим репозиторием: там лежит сборка для скачивания и форма обратной связи.

Отдельный пакет для каталога модов Thunderstore собирается из `thunderstore/` и не включает файлы BepInEx. Готовый архив для загрузки: `RoRCheatPanel-1.2.2-thunderstore.zip`. Он зависит от `bbepis-BepInExPack`.

## 1.2.0 beta

- NPC item catalog and shared named loadouts; spawn at the crosshair.
- Four-row card pagination, larger stage previews, clearer active artifact icons, RU/EN/ES UI improvements.
- Private host/co-op tools: per-player flight uses the native jetpack; real noclip and camera remain local. Some guest effects still require multiplayer verification.
- Tested startup against Risk of Rain 2 1.5.1.1; not a claim of full DLC or co-op compatibility.
