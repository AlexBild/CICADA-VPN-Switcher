<p align="center">
  <img src="Assets/cicada-vpn-switcher.png" width="180" alt="CICADA VPN Switcher icon">
</p>

# CICADA VPN Switcher

Небольшая утилита для Windows, которая включает и выключает AmneziaVPN одной
глобальной горячей клавишей.

> Проект не связан с AmneziaVPN и не является официальным продуктом команды
> AmneziaVPN.

## Возможности

- выбор одиночной функциональной клавиши или сочетания с `Ctrl`, `Alt` и `Shift`;
- подавление прежнего действия выбранной клавиши, пока программа запущена;
- подключение и отключение AmneziaVPN;
- автоматическое закрытие окна AmneziaVPN после успешного подключения;
- значок состояния и меню в системном трее;
- переназначение горячей клавиши;
- автоматический запуск вместе с Windows;
- выбор номера подключения AmneziaVPN;
- уведомления о состоянии VPN;
- установка без прав администратора;
- автономный EXE — отдельная установка .NET не требуется.

## Требования

- Windows 10 или Windows 11 x64;
- AmneziaVPN 4.8.12.9 или новее;
- хотя бы одно заранее настроенное и проверенное подключение в AmneziaVPN.

## Установка

1. Откройте раздел [Releases](../../releases/latest).
2. Скачайте `CICADA-VPN-Switcher-Setup-v1.1.0.exe`.
3. При необходимости сравните SHA-256 с файлом `SHA256.txt`.
4. Запустите установщик.
5. Выберите горячую клавишу и номер подключения.
6. Нажмите **Сохранить**.

По умолчанию используется подключение с индексом `0`. Индексация начинается с
нуля: первое подключение — `0`, второе — `1`, четвёртое — `3`.

## Обновление

Скачайте новый установщик из раздела [Releases](../../releases/latest) и
запустите его. Установщик закроет предыдущую версию CICADA VPN Switcher,
заменит её новой и снова запустит программу. Выбранная горячая клавиша,
номер подключения и настройка автозапуска сохранятся. Работающий процесс
AmneziaVPN и VPN-туннель при обновлении не завершаются.

## Как работает перехват клавиши

Программа устанавливает низкоуровневый клавиатурный hook Windows и проверяет
только выбранную пользователем клавишу и модификаторы. Назначенное на неё
действие не передаётся Windows, браузеру или другим приложениям. После закрытия
CICADA VPN Switcher исходное поведение клавиши возвращается.

Программа не записывает ввод с клавиатуры и не хранит историю нажатий.

## Конфиденциальность и безопасность

- нет телеметрии, аналитики и рекламных модулей;
- нет сетевых запросов к сторонним сервисам;
- VPN-ключи, конфигурации и учётные данные не читаются и не сохраняются;
- настройки хранятся локально в профиле текущего пользователя;
- для управления используется официальный параметр запуска AmneziaVPN и её
  локальный служебный канал;
- исходный код открыт для проверки.

Текущий установщик не подписан коммерческим сертификатом, поэтому Microsoft
SmartScreen может показать предупреждение **«Неизвестный издатель»**.

## Сборка из исходников

Требуется .NET 8 SDK:

```powershell
dotnet publish .\CicadaVpnSwitcher.csproj `
  -c Release `
  -r win-x64 `
  --self-contained true `
  -p:PublishSingleFile=true `
  -o .\publish
```

Безопасные smoke-тесты:

```powershell
dotnet run --project .\SmokeTests\CicadaVpnSwitcher.SmokeTests.csproj -c Release
```

В среде CI проверки, требующие установленную AmneziaVPN, автоматически
пропускаются.

## Удаление

Откройте **Параметры Windows → Приложения → Установленные приложения** и
удалите CICADA VPN Switcher.

## Лицензия

[MIT](LICENSE)

## Code signing policy

The project's [code signing policy](CODE_SIGNING_POLICY.md) describes the
maintainer roles, release approval process, and privacy commitments used for
signed releases.

Free code signing provided by [SignPath.io](https://signpath.io/), certificate
by [SignPath Foundation](https://signpath.org/).

Releases published before SignPath Foundation acceptance, including `v1.0.0`
and `v1.1.0`, are unsigned. Future release artifacts will be signed only after
the project is accepted and the corresponding signing request is approved.

See the project's [privacy policy](PRIVACY.md).
