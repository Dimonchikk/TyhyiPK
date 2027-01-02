<div align="center">

<img src="media/logo.svg" width="112" height="112" alt="Тихий ПК">

# Тихий ПК

**Менше шуму → тихіший і холодніший ПК.**<br>
Одна кнопка — і процесор з відеокартою працюють тихіше: окремі режими для CPU і GPU.<br>
Датчики, автоматика, енергія в гривнях, захист і очищення диска — в одному вікні українською.<br>
Безкоштовно, без реклами, з відкритим кодом.

[![Build](https://img.shields.io/github/actions/workflow/status/Dimonchikk/TyhyiPK/build.yml?label=Build&logo=github)](https://github.com/Dimonchikk/TyhyiPK/actions/workflows/build.yml)
[![Release](https://img.shields.io/github/v/release/Dimonchikk/TyhyiPK?label=Release&color=4c1)](https://github.com/Dimonchikk/TyhyiPK/releases/latest)
[![License](https://img.shields.io/github/license/Dimonchikk/TyhyiPK?label=License&color=2ea44f)](LICENSE)
[![Завантажень](https://img.shields.io/github/downloads/Dimonchikk/TyhyiPK/total?label=%D0%97%D0%B0%D0%B2%D0%B0%D0%BD%D1%82%D0%B0%D0%B6%D0%B5%D0%BD%D1%8C&color=2ea44f)](https://github.com/Dimonchikk/TyhyiPK/releases)
[![Windows](https://img.shields.io/badge/Windows-10%2F11-0078d4)](#встановлення)
[![C#](https://img.shields.io/badge/C%23-.NET%20Framework%204-512bd4?logo=dotnet&logoColor=white)](#збирання)
[![Розмір](https://img.shields.io/badge/%D0%A0%D0%BE%D0%B7%D0%BC%D1%96%D1%80-~5.7%20MB-e05d44)](https://github.com/Dimonchikk/TyhyiPK/releases/latest)
[![Telegram](https://img.shields.io/badge/Telegram-@tyhyi__pk-2aabee?logo=telegram&logoColor=white)](https://t.me/tyhyi_pk)

### [⬇️ Завантажити останній реліз](https://github.com/Dimonchikk/TyhyiPK/releases/latest/download/Tykhyi-PK-setup.exe) · [Встановлення](#встановлення) · [Можливості](#можливості) · [Збірка](#збирання) · [Сайт](https://dimonchikk.github.io/TyhyiPK/)

---

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="screenshots/home-dark.png">
  <img src="screenshots/home.png" width="800" alt="Головне вікно «Тихого ПК»">
</picture>

</div>

---

## Можливості

| | |
|---|---|
| 🌀 **Режими** | «Дуже тихий», «Тихий», «Звичайний», «Прискорений», «Супер» — окремо для процесора й відеокарти. Для карти ще «ШІ»: ліміт 90% і примусові вентилятори під локальні моделі. |
| 🤫 **Тиша** | Оцінка тиші зі 100, шумомір (мікрофон порівнює режими на слух, нічого не записує), тихі звуки (дощ, море, вогнище) і «тиха година» за Ctrl + Alt + T. Пошук по програмі: Ctrl + K. |
| 🎮 **Ігри** | Пресети графіки для 50 ігор, статистика температур і межа градусів: біля неї вентилятори крутяться на 100%, а процесор і карта пригальмовують, поки не охолонуть. |
| 🌡️ **Датчики** | Температури, навантаження, споживання, оберти кулерів, батарея, диски й графік за 10 хвилин. |
| 🤖 **Автоматика** | Сама вмикає потрібний режим для ігор, ШІ-моделей (Ollama, LM Studio), ночі, батареї й перегріву. |
| ⚡ **Енергія** | Скільки ПК бере з розетки і скільки це коштує в гривнях — за день, тиждень і місяць. |
| 🛡️ **Сервіс** | Перевірка Defender, пошук майнерів, мережа, очищення диска, ШІ-моделі на всіх дисках (Ollama, llama.cpp, LM Studio) з видаленням у Кошик, тест швидкості інтернету, оновлення Windows. |
| 🎨 **Вигляд** | Світла, темна й прозора тема «Скло», вікно на весь екран у дві колонки, живий вентилятор біля годинника. |
| 🌐 **Мова Windows** | Уся Windows українською чи будь-якою з 43 мов одним натиском: програма сама завантажує мовний пакет і вмикає його. |
| 🔔 **Оновлення** | Програма сама перевіряє нові версії на GitHub, а новини виходять у [Telegram-каналі](https://t.me/tyhyi_pk). |

<div align="center">

| Показники | Енергія |
|:---:|:---:|
| <picture><source media="(prefers-color-scheme: dark)" srcset="screenshots/sens-dark.png"><img src="screenshots/sens.png" width="400" alt="Показники"></picture> | <picture><source media="(prefers-color-scheme: dark)" srcset="screenshots/energy-dark.png"><img src="screenshots/energy.png" width="400" alt="Енергія"></picture> |
| **Автоматика** | **Тема «Скло»** |
| <picture><source media="(prefers-color-scheme: dark)" srcset="screenshots/rules-dark.png"><img src="screenshots/rules.png" width="400" alt="Автоматика"></picture> | <img src="screenshots/home-glass.png" width="400" alt="Тема «Скло»"> |

</div>

## Встановлення

1. Завантаж **[Tykhyi-PK-setup.exe](https://github.com/Dimonchikk/TyhyiPK/releases/latest/download/Tykhyi-PK-setup.exe)** з останнього релізу.
2. Запусти його. Програма встановиться в `%LOCALAPPDATA%\Programs\TyhyiPK` і створить ярлик на робочому столі.
3. Якщо з'явиться синє вікно **«Windows захистила ваш ПК»** — натисни **«Докладніше» → «Все одно виконати»**. Це звичайна перевірка SmartScreen для програм без платного підпису.
4. Щоб бачити температуру й споживання процесора, встанови драйвер **[PawnIO](https://pawnio.eu/)** — програма запропонує це наприкінці. Без нього все інше працює.

Потрібна Windows 10 або 11. .NET Framework 4 уже є в системі — нічого додатково встановлювати не треба.

## Збирання

Програма збирається стандартним компілятором `csc.exe` з .NET Framework — без Visual Studio.

```powershell
git clone https://github.com/Dimonchikk/TyhyiPK.git
cd TyhyiPK
./src/build.ps1
```

Готові `TyhyiPK.exe` і `Tykhyi-PK-setup.exe` з'являться в папці `src`. Бібліотеку датчиків LibreHardwareMonitor скрипт завантажує сам і вшиває в exe.

**Релізи** збирає GitHub Actions ([build.yml](.github/workflows/build.yml)): запуск з номером версії → збирання на Windows → чернетка релізу з описом із [CHANGES.md](CHANGES.md). Після публікації бот сам пише допис у Telegram-канал.

## Як влаштовано

- **Мова й платформа:** C# 5, .NET Framework 4, Windows Forms, AnyCPU.
- **Інтерфейс:** власні елементи (бокове меню, картки, перемикачі, графіки) намальовані вручну — у [`src/Shell.cs`](src/Shell.cs), [`src/Controls.cs`](src/Controls.cs), [`src/Ui.cs`](src/Ui.cs).
- **Режими:** процесор — через плани живлення Windows ([`src/Core.cs`](src/Core.cs)), відеокарта — ліміт потужності через `nvidia-smi` ([`src/Gpu.cs`](src/Gpu.cs)).
- **Датчики:** [LibreHardwareMonitor](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor) + драйвер [PawnIO](https://pawnio.eu/) ([`src/Lhm.cs`](src/Lhm.cs)).
- **Історія змін:** [CHANGES.md](CHANGES.md).

## Ліцензія

[MIT](LICENSE) © Дмитро Бричнік. LibreHardwareMonitor поширюється за ліцензією MPL 2.0, див. [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

<div align="center"><sub>Зроблено в Україні 🇺🇦</sub></div>
