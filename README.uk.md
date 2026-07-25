# Silksong Cheats

Ігрове чит-меню для **Hollow Knight: Silksong**, яке працює **нативно на Apple Silicon (M1–M5)** — без Rosetta, Wine чи CrossOver.

[In English](README.md)

<sub>Безсмертя · нескінченне здоров'я · нескінченний шовк · нескінченні розарії · нескінченні shell shards · вбивство з одного удару</sub>

---

## Навіщо це

Усі опубліковані моди для Silksong націлені на **BepInEx 5**, а BepInEx 5 не здатен завантажитись у цій грі взагалі: він гине всередині MonoMod ще до створення власного логера — і на Apple Silicon, і під Rosetta. MelonLoader-збірки теж не рятують: MelonLoader не підтримує macOS.

Тобто на Mac не було чого встановлювати. Цей репозиторій — відсутня ланка: стек модлоадера, який справді інжектиться на arm64, плюс плагін, зібраний під нього.

Якщо у вас Windows або Linux — усе це не потрібне: беріть звичайний [BepInEx-пак](https://thunderstore.io/c/hollow-knight-silksong/p/silksong_modding/BepInExPack_Silksong/) і будь-який мод.

## Вимоги

- Будь-який Mac на Apple Silicon — **M1, M2, M3, M4 або M5**, включно з варіантами Pro/Max/Ultra (MacBook Air, MacBook Pro, iMac, Mac mini, Mac Studio, Mac Pro). Нічого тут не прив'язано до конкретного чипа: усі покоління виконують той самий arm64-слайс, тож стек поводиться однаково. Розроблено й перевірено на M1 Pro, macOS 27.
- Intel-Mac теж має працювати, і цей проєкт там так само потрібен: universal-Doorstop містить x86_64-слайс, а BepInEx 5 падає там з тієї ж причини в MonoMod, яка не залежить від архітектури. Не перевірялось — відгуки вітаються.
- Hollow Knight: Silksong зі Steam, збірка Unity Mono
- `curl` і `unzip` (є в macOS з коробки)
- .NET SDK — лише для збірки плагіна; `build.sh` сам поставить локальну копію, якщо SDK немає

## Встановлення

```sh
git clone https://github.com/IvanSnezhok/silksong-cheats.git
cd silksong-cheats
./build.sh      # збирає плагін під вашу гру
./install.sh    # ставить BepInEx 6 + Doorstop і розгортає плагін
```

Обидва скрипти розраховують на стандартний шлях Steam. Якщо гра лежить інде — вкажіть теку:

```sh
./build.sh   "/шлях/до/Hollow Knight Silksong"
./install.sh "/шлях/до/Hollow Knight Silksong"
```

`install.sh` копіює ваші сейви в `~/Desktop/silksong-saves-backup`, перш ніж щось чіпати.

## Запуск

Запускайте через **`Play with cheats.command`** у теці гри — подвійним кліком з Finder, або:

```sh
open "$HOME/Library/Application Support/Steam/steamapps/common/Hollow Knight Silksong/Play with cheats.command"
```

> **Не запускайте зі Steam.** Steam не передає `DYLD_INSERT_LIBRARIES`, тому модлоадер не інжектиться і гра просто стартує без модів.

Меню в грі відкривається клавішею **`\`** або **`'`**.

Обидва варіанти зроблено навмисно: `'` розпізнається за *символом*, тому спрацьовує і ASCII-апостроф, і український `ʼ` (U+02BC), і типографський `'` (U+2019) — за будь-якої розкладки. А `\` розпізнається за *фізичною клавішею* — саме там сидить апостроф в українській розкладці. Змінити можна в `BepInEx/config/com.silksong.cheats.cfg`:

```ini
[Keybinds]
GUI Toggle Key = Backslash
```

Приймається будь-яке ім'я з [`UnityEngine.KeyCode`](https://docs.unity3d.com/ScriptReference/KeyCode.html). У самому файлі перелічено всі допустимі значення; зміни підхоплюються з наступним запуском — перезбирати нічого не треба.

## Що вміє меню

| Перемикач | Дія |
|---|---|
| Invincibility | Блокує будь-яку шкоду Горнет |
| Infinite health | Постійно поповнює здоров'я |
| Infinite silk | Тримає спул шовку повним |
| Infinite rosaries | Тримає розарії на ліміті гри |
| Infinite shell shards | Тримає shell shards на ліміті гри |
| Insta-kill enemies | Будь-який удар нігтем вбиває миттєво |
| Nail deals no damage | Навпаки — для пацифістських проходжень |

Плюс разові кнопки: поповнити шовк, поповнити здоров'я, `+10000` розаріїв, `+10000` shell shards, і **Close menu** — щоб вікно завжди можна було закрити мишею.

Два чесних обмеження:

- **Множника шкоди не існує.** Гра дає лише `Normal` / `InstaKill` / `NoDamage` і нічого проміжного, тож множник означав би патчинг самого розрахунку шкоди. Замість нього — insta-kill.
- **«Нескінченна» валюта означає «зафіксована на ліміті»**, а не справді безмежна: ліміт — власний ліміт гри, а плагін використовує рідні методи `AddGeo`/`AddShards`, які обрізають значення.

## Ачівки Steam

Ачівки працюють і з увімкненими читами. Якщо не хочете отримувати їх таким чином — грайте в окремому слоті збереження.

## Усунення несправностей

Спершу читайте `BepInEx/LogOutput.log` у теці гри — він відповідає майже на все.

**Гра запускається, але модів немає.** Ви запустили її зі Steam. Використовуйте `Play with cheats.command`.

**Файлу `LogOutput.log` немає взагалі.** Doorstop не інжектнувся. Перевірте архітектуру:

```sh
lipo -archs libdoorstop.dylib   # має бути arm64
```

Якщо там лише `x86_64` — у вас не той Doorstop, перезапустіть `install.sh`. Також переконайтесь, що в Get Info застосунку **знято** галочку «Open using Rosetta»: цей стек працює нативно.

**`inserted dylib could not be loaded ... have 'x86_64', need 'arm64'`.** Та сама причина: Doorstop без arm64. Версії 4.4.1 і старіші для macOS — тільки x64; universal з'явився у 4.5.0.

**У теці гри з'явився `preloader_*.log`.** BepInEx впав під час preload. Якщо у стеку згадується `HarmonyInteropFix` чи `ConsoleSetOutFix` усередині `MonoMod.RuntimeDetour` — поверх стека встановився BepInEx 5; перезапустіть `install.sh`.

**Меню не відкривається.** Подивіться, яку клавішу гра справді бачить: у логу при старті вказано активну прив'язку. Деякі розкладки шлють несподіваний `keyCode` — прив'яжіть ту фізичну клавішу, яку тиснете, або скористайтесь кнопкою `Close menu` і мишею.

**`[Error : BepInEx] Unable to start Unity log writer`.** Нешкідливо — BepInEx просто не може дублювати свій вивід у Unity-лог. Власний `LogOutput.log` пишеться нормально.

## Як воно працює

Повний розбір — у **[docs/why-this-stack.md](docs/why-this-stack.md)**: чому падає BepInEx 5, чому артефакт `macos-x64` правильний для arm64, чому інжектиться лише verbose-Doorstop, і що за вбудований `CheatManager` рухає цим плагіном.

## Збірка

```sh
./build.sh
```

Проєкт посилається на збірки гри за місцем — нічого захищеного авторським правом тут не зберігається й не поширюється. Тому ж немає й CI-збірки.

## Подяки

Побудовано на [BepInEx](https://github.com/BepInEx/BepInEx) і [UnityDoorstop](https://github.com/NeighTools/UnityDoorstop). Самі чит-перемикачі — це `CheatManager` від Team Cherry, залишений у релізній збірці.

## Ліцензія

MIT — див. [LICENSE](LICENSE).
