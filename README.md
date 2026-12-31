# The Reading Gate

*[Infomercial voice]* Is your life currently being ravaged by ADHD? Do you struggle to start the things you actually enjoy, even though you DO really like them, and you KNOW they'd be good for you, and you KNOW you'd have fun if you just got the ball rolling? Do you want the decision of what and how much to read to reach your goals taken out of your hands? Have you said, dozens of times, that you wish someone would just lock you in a room and wouldn't let you out until you could read a book or finish a visual novel in Japanese?

Brother, I built that room. I made it for me, and so I made it for you. I'm giving it away in the hopes that it can help you get to where you want to be.

**The Reading Gate** is an opinionated, stubborn little bastard of a helper program that works alongside other Japanese learning tools and productivity software to make the choice between reading and screwing around on Discord require way less willpower. It locks you out of most things on your computer, and the only way out is by reading.

![The Today screen: 22m left today, a health bar for the Tsundoku, and three books with how much of each has been read](pictures/today-full.png)

> **NOTE: This program was coded exclusively by AI.** The ideas, customization options, testing, and kvetching are my own. If that's a dealbreaker, no hard feelings, I get it. This is so you can make an informed decision.

**[Download it](../../releases/latest)** · [Setting it up](#setting-it-up) · [When it locks](#when-it-locks) · [Getting out in an emergency](#getting-out-in-an-emergency)

## Here's the pieces that make it work

- **[Cold Turkey](https://getcoldturkey.com).** A website and application blocker to keep distractions out of reach. It does the hard part of making it a pain in the ass to avoid reading. You can just pick the time-wasters and leave the rest open, or you can use my thermonuclear draconian method, blocking **everything** except the absolute bare minimum (the Gate can set that one up for you). The free version is all you need, since the Gate closes applications by itself. Pro is a one-time payment, if you want to support the developer or you need something tougher that's tamper-proof.
- **Hoshi Reader.** ([Desktop](https://github.com/Manhhao/Hoshi-Reader-Desktop), [Android](https://github.com/HuangAntimony/Hoshi-Reader-Android), and [iPhone](https://github.com/Manhhao/Hoshi-Reader)) A Japanese ebook reader. It keeps statistics of everything you read, offers dictionary look-ups, syncs your place if you read on another device, the works. The Gate goes by the desktop version's statistics, so that's the one you need. Reading on your phone or tablet still counts, as soon as it syncs and you open Hoshi on your computer.
- **[Game Sentence Miner](https://github.com/bpwhelan/GameSentenceMiner).** For video games and visual novels. It offers text hooking, OCR, a pop-up dictionary on hover, and statistics for everything you read. If you're into Anki, it creates one-click vocab flashcards, and it supports Jiten Reader for SRS while you read.
- **[Jiten](https://jiten.moe).** SRS flashcards, vocabulary, length, and difficulty information for JP media. You can make finishing your reviews a requirement to unlock anything.
- **[NihongoTracker](https://nihongotracker.app).** For logging your sessions. The information is filled in automatically from your reading data, and you can add notes or commentary straight from the Reading Gate.

You need either Hoshi Reader's desktop app or Game Sentence Miner, so the Gate can see that you've read. Everything else is optional.

## Meet your opponent

It's you, legend. The Tsundoku is a monster made from your backlog: every book collecting dust you were totally gonna read, every game that you started for 10 minutes and gave up on even though you said you were gonna get back to it eventually. It hoards stories it will never experience, and your job is to beat it by doing what it can't: Actually Reading. This is the thing standing between you and freedom. Reach your goal, the beast is defeated, and everything opens... until next time.

![The Tsundoku: two eyes glaring out from under a book, on top of a heap of other books, with 230,381 HP left](pictures/tsundoku.png)

## When it locks

Up to you, and it doesn't have to lock at all if you'd rather not. I designed it to turn my entire computer into a paperweight for as long as it takes to get me to read, but I respect that not everyone needs my level of intervention, so you can be less insane about it if you just need the occasional push. The options you get are:

- **Locked on demand.** Everything's open until you press **Lock the Gate**, and then it stays locked until you've read enough. If you go to bed first, it's open again in the morning. Be the master of your own destiny and use it when you need it.
- **Locked every day.** For when you can't give yourself the choice. It's already locked when you wake up, and it opens once you've read enough. You can switch whenever you like. If it's locked at the time, the change waits until it opens.
- **Unlocked.** It counts what you read, shows you what's left of the day, and gives you a boss to fight, but everything remains open to you.

It can feel like a big commitment, so I want to take as much doubt and worry out of the process as I can. If it sucks, hit the bricks. You can uninstall right from the Options menu, so play around with it and see how it feels.

![The Today screen with nothing locked: "Open until you lock it," and one long button along the bottom, "Lock the Gate until I've read for 30m"](pictures/button.png)

## The main loop

- **Unlocked:** You open, you read, you win! Simple as.
- **Locked on demand:** You press the button, your distractions close, and you're free once you hit the goal you set.
- **Locked every day:** The program opens when you start your computer for the day, and it stays locked until you finish your daily amount, whatever that happens to be.

That last one wakes up when you do, and it doesn't care if that's 7am or 7pm. This is certified Sleep Disaster Gremlin-friendly. You get an overview of what's on the docket and a button to **Start the day.** You can add an optional extra box that has to be ticked for things like taking your medication, doing Anki, whatever you want. When you're going to bed, press **End the day**, or just shut your computer down.

![The wake-up screen: "Good morning," 30m today, three books, and a box to tick for a glass of water](pictures/morning.png)

If you'd like more structure than "read whatever", set up some Projects. You can have three active at a time, to prevent juggling too much and spreading yourself thin. Pick a book or game and however much of it you'd like to read a day. It shows up on the main dashboard screen so you always know what's on your plate.

You can set a deadline if you're into those, but it's not required by any means. The commitment level is adjustable; getting ahead can give you days off or a lighter load, and missing a day doesn't punish you or make you do double the next, it just balances the remaining workload across however many days are left. The whole point is making things easier to achieve, not to make you feel like shit.

![The Projects screen: three books on the go, one waiting, and three finished](pictures/projects.png)

**You get the choice of how hard you want to go:**

- **Firm:** the Gate stays locked until you've finished what's required for the day. These are your challenge runs or book clubs with a set deadline. You can only make it easier while the Gate's open, so you can't let one impulse derail your plans. If you fall too far behind for whatever reason and won't be able to make it, you can pick a new date, switch to Flexible, or shelve it right away, no waiting.
- **Flexible:** any reading opens the Gate. Getting too far behind just means the date moves by itself, and the daily share goes back to what it was.

**If the idea of a bunch of quotas staring at you is scary and overwhelming:** Gentle view shows you one title and only ever asks for 5 minutes at a time. That's all. You can cycle through options and take it in chunks at your own pace. Switching back to Full view for the whole picture is only ever one click away.

![Gentle view: 2m more of one book, and nothing else](pictures/today-gentle.png)

## Blocking

- **Websites:** Cold Turkey does this part with an extension for every browser you use. Pick one of your own blocks for the Gate to turn on and off. If you don't want to go through the hassle, my version blocks the whole internet.
- **Programs:** the Gate does this part. Pick what distracts you from the list, and it automatically closes whenever the lock is active. If it's already open, you get 2 minutes to finish up. **Save your shit twice, or it will get nuked.** You can take a program off the list whenever the Gate's open. It never closes Hoshi Reader, Game Sentence Miner, OBS, a screen reader, or a part of Windows.

## Breaks

You don't have to do everything in one shot! Any active time spent reading earns you break time that you can spend on demand: 1 minute of break for every 2 minutes of reading. (Customizable.) This is different from your typical Pomodoro in that you can't just wait it out doing nothing, since it only counts the time you read, and you don't have to spend your break all at once. Use it for a couple minutes to check Discord or watch a video while you eat, and save the rest for when you're ready. It resets each day, no carry-over.

(Note that a break can take up to 2 minutes to start. Cold Turkey's lock has to run out first, so it can't be instant, sorry. Grab some water or take a bathroom break.)

## Options

Nearly every aspect of the Gate's look, feel, and function can be customized. Set the rules for how restrictive (or not) you want the program to be, and change how much you'd like to read a day whenever you want. Pick between 10 different Room themes, each with their own extra bit of flair to make them feel pleasant to read in.

![The same Today screen in all ten rooms, a slice of each: Onibi, Hanami, Chaya, Onsen, Rokushou, Ramune, Hoshizora, Tomoshibi, Tasogare, and Naraku](pictures/rooms.png)

![Options, Rules: when it locks, starting with Windows, easier changes, breaks, Jiten reviews, the morning check, the reminder before midnight, and the weekly check-in](pictures/rules.png)

**Changes happen right away. If the Gate's locked, anything that makes it easier waits until it opens.** If you don't trust yourself with that, you can have easier changes take 7 days instead, and you can always change your mind before the week is up.

**A reminder before midnight:** Optional and off by default. If you've still got Jiten reviews or nothing logged on NihongoTracker, it pops up once to let you know.

## Other features

**Achievements:** The Reading Gate has built-in achievements to make monkey brain a little more excited. You can set a long-term goal (a year-long battle with the Tsundoku, for instance) or challenge yourself to read different kinds of books. It keeps track of your lifetime total across all reading, and there are different tiers to make sure you're always climbing and making progress.

![Achievements: tiers for characters read and books finished, and goals that you set a book for](pictures/achievements.png)

**Readathons:** Lock In Mode. Set aside a day, or just the rest of tonight, for nothing but reading. The Gate stays locked no matter how much you've read, and only opens for breaks until the hour you set. You can book one ahead of time, and once it starts, there's no turning it off early. If you're reading along with friends in a call, take that program off your list before it starts.

**Weekly Check-ins:** Optional and off by default. One day every week (customizable), get a summary of what you read, write out how you feel about your progress, anything that needs attention, and what you hope to accomplish next week.

**Reports:** These make themselves every Wednesday. They're built based on whatever information the Gate has access to, so you can look back on your NihongoTracker session commentary, keep track of your Jiten retention, and see the overall trend of your reading habits across every single week.

![A weekly report: time read, characters, sittings, and a bar for each day](pictures/report.png)

**ゆる読み** "Loose reading": reading without stopping to look anything up. Skim, skip the boring bits, jump around, and reread. The Tadoku method for some folks, "Swiss cheesing" for AJATT oldheads. This is made for perfectionists who literally have to train themselves to be chill with sloppiness. (In other words: me <3) You can mark any session or a whole book as ゆる読み, as long as that book doesn't have a deadline or a daily amount. Its time counts for the day like everything else, but not its characters, since there's no way of knowing what actually got read.

**Rough patch check-in:** Optional and off by default, for when it locks every day. After 3 days in a row under 15 minutes of reading, something might have gone wrong, so the Gate opens a short little flowchart to check in with you. It asks if you've eaten and slept, and offers some solutions to try if you're Going Through It. (+ jokes, I hope it makes you smile.) You can stop whenever, and it opens the Gate for an hour to give you some chill time. Obviously, no program is going to cure mental illness, but it's my hope that offering some low-pressure, compassionate questions can make it easier to look after yourself.

![The rough patch check-in: "How are you feeling?"](pictures/check-in.png)

## Setting it up

You need Windows 10 or 11, and either Hoshi Reader's desktop app or Game Sentence Miner. Everything else is optional.

1. [Download ReadingGate.exe](../../releases/latest), and open it. If your browser says that it isn't commonly downloaded, choose **Keep**.
2. **Windows will warn you about it,** because it isn't signed. A certificate costs money, and this is free. If you're fine with that, click **More info**, then **Run anyway**. (If there's no **Run anyway**, that's Windows 11's Smart App Control, which doesn't let unsigned programs through at all. It's in Windows Security > App & browser control, and whether to turn it off is up to you.)
3. It asks you one thing at a time, and that's it.

It only runs while you have its window up, and closing that closes all of it. (Unless something's still locked. Nice try.) Whatever you read in between still counts the next time you open it. If you'd rather have it always there, in your system tray, you can turn on **Start with Windows** in Options > Rules. Locking every day needs that, so picking it turns it on for you.

There's nothing else to install, and it never asks to be an administrator. If you'd rather build it yourself, run `program\build.ps1`, which uses the compiler that comes with Windows.

## What it can't stop

You. It's built to support your habits, but it's not bulletproof on its own, and if you really want to weasel out of it, you'll find a way. If you need something that you really can't get around, Cold Turkey Pro is made for that. One-time payment, no subscription, and it makes itself super hard to tamper with. If you find yourself constantly wriggling out of your commitments (like me <3), it's worth the purchase.

## Getting out in an emergency

Something urgent came up, or the Gate has gone wrong. You're not trapped forever. **The same steps are in the program, too,** in Options > Upkeep.

**If it starts with Windows** (it does if it locks every day):

1. Open **Task Scheduler** (press the Windows key, and type its name).
2. Click **Task Scheduler Library** on the left, find **Reading Gate**, right-click it, and choose **Disable**.
3. Right-click it again, and choose **End**.

Within 2 minutes, everything's open. To bring it back, choose **Enable** in the same place, and then **Run**.

**If it doesn't:**

1. Open **Task Manager** (press Ctrl, Shift, and Esc together).
2. Find **Reading Gate**, right-click it, and choose **End task**.

Within 2 minutes, everything's open. It's still locked if you open it again before you've gone to bed.

**To remove it for good,** go to Options > Upkeep > Remove the Gate. It goes right away, and it asks whether to keep your data.

## Your data

All of it stays on your computer, in `%APPDATA%\Reading Gate`. There's no account, and nothing is collected.

- The Gate only reads from Hoshi Reader and Game Sentence Miner. It never changes anything of theirs.
- It backs itself up once a day, and keeps the last two weeks. You can put one back from Options > Upkeep, or save one file for moving to another computer.
- It talks to Jiten and NihongoTracker, but only if you give it a key. Keys are encrypted by Windows, and they're never in a back-up. You can revoke API keys at any time for any reason in the sites' respective settings.
- Once a day, it asks GitHub whether there's a new version. It never downloads one until you press Update, and you can turn the asking off. Both are in Options > Upkeep.

## Legal stuff

The fonts are Comfortaa and BIZ UDPGothic, both under the SIL Open Font License. The licenses are in `program\fonts`.

Everything else is in the public domain, under the [Unlicense](LICENSE). I didn't do shit except ask for the program I wanted for myself, so I don't feel right telling other people what they can and can't do with it. If you want your own version that does exactly what you need it for, I love you and you deserve it. (I will personally be mad if you try to charge money or make it into a subscription, but like. What am I gonna do about it. Just don't be a dick, okay.)
