# Silans RoR Admin Panel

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

Основная DLL панели остаётся 3.6.3. Новые правки живут в `RoRCheatPanel.Channel.dll`. В окне панели отображается версия **1.2**.

## Как репозиторий остаётся актуальным

После правок в этой папке скрипт `scripts/sync-github.ps1` коммитит изменения и пушит их в этот репозиторий. В Cursor тот же скрипт запускается в конце сессии агента, поэтому правки, сделанные вместе с агентом, тоже попадают на GitHub. Сайт https://ror-cheat-panel.netlify.app обновляется вместе с этим репозиторием: там лежит сборка для скачивания и форма обратной связи.

Отдельный пакет для каталога модов Thunderstore собирается из `thunderstore/` и не включает файлы BepInEx. Готовый архив для загрузки: `RoRCheatPanel-1.2.0-thunderstore.zip`. Он зависит от `bbepis-BepInExPack`.

## 1.2.0 beta

- NPC item catalog and shared named loadouts; spawn at the crosshair.
- Four-row card pagination, larger stage previews, clearer active artifact icons, RU/EN/ES UI improvements.
- Private host/co-op tools: per-player flight uses the native jetpack; real noclip and camera remain local. Some guest effects still require multiplayer verification.
- Tested startup against Risk of Rain 2 1.5.1.1; not a claim of full DLC or co-op compatibility.
