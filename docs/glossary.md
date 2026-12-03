# Glossary

The terms used in the English and Russian interface, the README files and the logs. Use these words when you write texts, so that the two languages and the code stay consistent. In the code, interface texts are in `web/src/i18n/en.ts` and `web/src/i18n/ru.ts`, and backend messages are in `src/Stowage.Core/Texts/EnglishTexts.cs`, with Russian versions in `ru.ts` under `backend`.

## Main concepts

| English | Russian | Meaning |
|---|---|---|
| torrent | раздача | A finished download in Transmission. |
| placement | раскладка | Filing one torrent into the library: its plan, the files placed and the result. |
| plan | план | Where each file of a torrent goes. Built before anything changes on disk. |
| place, placing | разложить, раскладка | Create the planned files in the library. |
| library | библиотека | The folders where Stowage files torrents, such as `Movies` and `Series`. |
| library root | корень библиотеки | The folder mounted as `/data` that holds both the downloads and the library. |
| download folder | папка загрузок | Where Transmission keeps downloads, given as Transmission sees it and from the library root. |
| destination folder | папка назначения | A category's folder in the library, from the library root. |
| category | категория | Where and how a kind of torrent is placed: folder, layout, method, cleanup. |
| rule | правило | Conditions that pick a category for a torrent. The first matching rule wins. |
| label | метка | A Transmission label of a torrent, used in rules. |
| tracker | трекер | The tracker host of a torrent, used in rules. |
| name pattern | шаблон имени | A regular expression matched against the torrent name. |
| path template | шаблон пути | A destination path built from tokens such as `{title}` and `{season:00}`. |
| token | токен | A placeholder in a path template. |
| journal | журнал | The list of everything Stowage did, with levels and a filter by torrent. |
| diagnostics | диагностика | Checks of Transmission, the download folder and each category folder. |
| Getting started | Начало работы | The card that lists what is left to set up. |
| Downloads (page) | Раздачи (страница) | The main page with torrents and their placements. |

## Methods and layouts

| English | Russian | Meaning |
|---|---|---|
| hardlink | жёсткая ссылка, хардлинк | A second name for the same file. Takes no space; needs one file system. |
| copy | копия | A full copy of the file; works across disks. |
| move | переместить | Hardlink the files, then remove the torrent with its data. |
| As in the torrent | Как в раздаче | Layout that keeps the folders of the torrent. |
| All files in one folder | Все файлы в одну папку | Layout that puts every file directly in the destination. |
| By template | По шаблону | Layout built from a path template. |
| staged file | промежуточный файл | A temporary file in the destination folder, verified before it gets its final name. |
| collision | конфликт имён | The destination file already exists. Options: stop with an error, skip the file, add a number to the name. |
| rollback | откат | Removing the placed files of a placement; the source files stay. |

## Modes

| English | Russian | Meaning |
|---|---|---|
| Dry run | Пробный режим | Stowage only builds plans and changes nothing on disk. |
| Approval | С подтверждением | Each plan waits for approval before placing. |
| Automatic | Автоматически | Plans are placed right away. |

## Cleanup

| English | Russian | Meaning |
|---|---|---|
| cleanup | очистка | Removing a placed torrent from Transmission. |
| After a threshold | После порога | Remove after the seeding days or the ratio are reached. |
| Right after placing | Сразу после раскладки | Remove as soon as every file is verified. |
| seeding days | дней раздачи | How long the torrent has seeded. |
| ratio | ратио | Uploaded divided by downloaded. |

## Placement statuses

| English | Russian |
|---|---|
| Needs review | Нужен разбор |
| Awaiting approval | План готов |
| Placing | Раскладывается |
| Placed | Разложено |
| Failed | Ошибка |
| Ignored | Пропущено |
| Rolling back | Откатывается |
| Rolled back | Откат выполнен |
| Removing torrent | Очистка загрузок |

## Journal levels

| English | Russian |
|---|---|
| Info | Информация |
| Warning | Внимание |
| Error | Ошибка |
