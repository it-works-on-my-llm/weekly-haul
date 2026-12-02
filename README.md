# Pull List

*Working title. The name will change before the first release.*

**Step back into any week of comics.** Pick a date, say the first week of March 1999, and see every DC and Marvel comic that came out that week. Keep track of what you've read, build reading lists, or open a fictional comic shop and live through the releases one week at a time.

Free and open source. Works offline. Runs on Windows, macOS and Linux.

> 🚧 **Early days.** Pull List is in active development and there's nothing to download yet. Watch or star the repo to hear when the first release is out.

## What you can do

### Browse any week

Choose a date and see that week's new comics, with the cover prices of the time. Step forward and back a week at a time, jump to any date, and bookmark weeks you want to come back to. Filter by publisher, by imprint (Vertigo, MAX and others), or by single issues versus collected editions.

### Run your own comic shop

Sim mode is a fictional shop you visit once a week. Add the series you follow to your pull list, and each week's new issues wait in your pull box until you pay for them. Give yourself a paycheck, a starting budget, or unlimited money.

By default the shop keeps real time: one shop week passes for every real week. Come back after a month away and a month of comics is waiting for you. You can have as many save slots as you like, say a 1986 run in one and a 1999 run in another.

### Keep track of your reading

Mark issues as read, owned or wanted. You never have to buy anything to mark it read. Mark a whole run as read in one go, and see your progress by publisher and year.

### Make and share reading lists

Build reading lists with chapters and notes, and mark entries as essential, optional or skippable. Lists save as small files you can share and anyone can import. Follow a list and its issues are highlighted everywhere in the app.

## How it works: you bring the data

Pull List doesn't include any comic data. It uses the [Grand Comics Database](https://www.comics.org) (GCD), a huge catalogue of comics built by volunteers, which offers its data as a free download.

The first time you open the app, it walks you through setup:

1. Make a free account at comics.org and download the latest data file.
2. Point Pull List at the file you downloaded.
3. Wait a few minutes while it builds your release calendar.

When the GCD publishes a newer file, download it and import it again. Your reading history, lists and save slots are kept.

**Covers are optional.** Out of the box, each issue shows a clean title card with the series, issue number, date and price. If you'd like real cover images, you can add your own free Comic Vine API key in Settings.

## Privacy

No accounts, no ads, no analytics, no tracking of any kind. Everything stays on your computer. The app only goes online to check for updates and, if you've added a Comic Vine key, to fetch covers.

## Roadmap

See what's done, what's in progress and what's planned on the [public roadmap](https://github.com/users/it-works-on-my-llm/projects/1/views/1).

- **First release:** browsing any week, the comic shop (with everything always in stock), reading tracking, reading lists, optional covers, and installers that keep themselves up to date.
- **Next:** stock that sells out and restocks, a back-issue bin, ratings and notes, a guided mode that suggests a pull list from a reading list, and series and creator pages.
- **Later:** more publishers (Image, BOOM!, Dark Horse, IDW), more looks and themes, and optional sync between computers.

Pull List isn't a comic reader. When you buy an issue in the shop, it can open that issue in whichever reading service you use.

Have an idea? Share it in [Discussions](https://github.com/it-works-on-my-llm/weekly-haul/discussions).

## Contributing

It's early, so the most helpful thing right now is ideas and feedback in [Discussions](https://github.com/it-works-on-my-llm/weekly-haul/discussions). Code contributions are accepted under the MIT License; see [CONTRIBUTING.md](CONTRIBUTING.md) for how to report problems, build from source and send changes.

Please don't submit comic data, cover images or publisher logos. The project only ships software.

## Under the hood

Pull List is a native desktop app written in C# with [Avalonia](https://avaloniaui.net), so it starts fast and stays light. Build instructions will arrive with the first code.

## Credits

- Comic data comes from the **Grand Comics Database™** ([comics.org](https://www.comics.org)) and is licensed under [CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0/). You download it yourself, and it's never included in this project. The Grand Comics Database does not endorse Pull List.
- Optional cover images are provided through the [Comic Vine](https://comicvine.gamespot.com) API using your own key. Covers belong to their respective copyright holders.

## Disclaimer

Pull List is an unofficial fan project. It is not affiliated with, endorsed by, or sponsored by DC, Marvel, their parent companies, the Grand Comics Database, or Comic Vine. DC, Marvel, and all related titles and characters are trademarks of their respective owners. They're mentioned here only to describe what the app shows. The comic shop in Sim mode is fictional.

## License

The code is under the [MIT License](LICENSE). The data you import, from the Grand Comics Database and the Marvel Database, is under its own CC BY-SA licenses and never ships with the app. Notices for third-party software are in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
