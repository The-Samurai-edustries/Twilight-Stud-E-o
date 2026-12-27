# Twilight Stud-E-o

**One window for your Kingdom Hearts II mods (PC, Steam).** Drop a mod in, tick it, press Play. It works on top of
[OpenKH](https://openkh.dev/): your OpenKH mods, your ticks and OpenKH's own patcher, without going through its window every time.

![The Play page: a list of mods with ticks on the left; Player 1, Player 2, Donald, Goofy and Riku picked by name on the right, a big Play button, and a note about which mod wins](docs/play.png)

(The mods in these pictures are made up.)

## What it does
- **Play:** tick mods, put them in order, press **Play**. It builds them and starts KH2. Two mods want the same file? It tells you who wins.
  A build that goes wrong changes nothing.
- **Mods:** drop a zip, `.kh2pcpatch`, rar, 7z or folder anywhere on the window, or paste a GitHub link. You see what it is, who made it and
  what it fights with **before** anything is installed. Update or remove mods here too. Nothing gets deleted: removed ones can be put back.
- **Package:** pack several mods into one, and pick the winner for every file they fight over. (In OpenKH the higher mod always wins.)
- **Friend zip:** that same package as a zip, with install steps inside. Other people's mods need their maker's OK first, and it asks you about that.
- **Vanilla switch:** all mods off with one button, all back on with another. Nothing is deleted, the game's own files are never touched.
- **Saves:** a backup every day you open it, restore one game's save, or make a friend's save load on your Steam account.
- **Updates:** is there a newer OpenKH, or a newer version of a mod you got from GitHub? It asks first if it may check, and only tells you.

It also opens our other two tools, if you have them: [Swap-E](https://github.com/The-Samurai-edustries/Swap-E) (your voice in KH2's battles) and
[Station Mast-E-r](https://github.com/The-Samurai-edustries/Station-Mast-E-r) (draw on the stained glass, or put your face next to the HP bar).

![The Mods page: a mod that was just dropped in, with its maker, size and the buttons Install and tick it, Install, Never mind](docs/mods.png)

![The Package page: three mods ticked, and a table where each file two mods want has its own winner](docs/package.png)

## You need
- **Kingdom Hearts HD 1.5+2.5 ReMIX** on PC, the **Steam** version. On Epic it can't start the game or find your saves, and the rest is untested.
- **[OpenKH](https://openkh.dev/)**, set up for Kingdom Hearts II with Panacea on. Its setup wizard does both. Made and tested with release2-1816.
- The **.NET 10 Desktop Runtime** (x64) from Microsoft: <https://dotnet.microsoft.com/download/dotnet/10.0>
- Windows 10 or 11, 64-bit. 7-Zip, only for rar and 7z mods.

## Download
Grab **`Twilight-Stud-E-o-x.y.z.zip`** from the [latest release](../../releases/latest) (not "Source code"), unzip it anywhere and open
`app\Twilight Stud-E-o.exe`. It finds OpenKH by itself, or asks you for its folder. It isn't code-signed, so Windows may say it doesn't know
the program: **More info**, then **Run anyway**.

## Good to know
- **Close OpenKH's Mods Manager** while you use Play or Mods, so the two don't write the same list. You can still use OpenKH whenever you like: same mods, same ticks.
- **Who's who:** a mod named `<Somebody> as Sora` (or `as Donald`, `as Goofy`, `as Riku`, `as P2`) shows up by name on the Play page.
- **Two players:** with our [co-op mod](https://github.com/The-Samurai-edustries/kh2_screensplit_multyplayer) installed, you can switch it on and off here and pick
  player 2's own model (the mods its helper makes, named `... (player 2)`, are found by themselves).
- Some mods change files that OpenKH takes out of your game first. If you never extracted the game in OpenKH, those parts would silently go missing. The studio asks before it builds like that.
- Not here yet: collections, loose `.lua` scripts and the other Kingdom Hearts games. Use OpenKH for those.

**Settings** are in `studio-settings.json`, next to the `app` folder. Two you may like: `"MyNames": ["your name"]` (friend zips stop asking about your own mods)
and `"NeverShare": ["word"]` (a mod that mentions that word never goes in a friend zip).

## Is it safe?
- It never writes to the game's own files. Mods go where OpenKH puts them.
- Your OpenKH lists are backed up before every build and every switch, your saves before every restore (`backups`).
- It only goes online to get a mod you asked for, and for the update check if you said yes. Nothing about you is sent.
- `"app\Twilight Stud-E-o.exe" --selftest` runs its checks on made-up mods and saves, and writes `selftest.log`.

## Build it yourself
.NET 10 SDK and an OpenKH folder (the program uses OpenKH's own parts from there, none of them are in this repo):

```
dotnet publish src -c Release -o app -p:DebugType=None -p:Apps=C:/OpenKH/Apps
```

## Thanks
- **[OpenKH](https://github.com/OpenKH/OpenKh)** and everybody who works on it. The patching is theirs, and so is most of what anyone knows about these files.
- LibGit2Sharp, which comes with OpenKH, gets the GitHub mods.

AI helped make this mod studio, go make better ones. Made by Samurai (E-Dustries), coded with Claude. MIT licence.

Fan-made. Kingdom Hearts belongs to Disney and Square Enix.
