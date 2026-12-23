# The seam, and what moved it

Eight games sit on this engine, and about four fifths of the program is not about any of them.
That claim is only worth something if there is a record of what it cost to keep — so this file is
the ledger: every change to the seam, which game demanded it, and what would break without it.

The seam is three types and thirty-four members between them:
[`Rules`](src/Engine/Rules.fs) (7), [`Playable`](src/Table/Playable.fs) (22) and `Pulse` (5).
Everything else a game touches is vocabulary it may use and need not.

**The headline is what is missing from the table below.** Three of the eight games in this
repository — Diplomacy, Compile and Life — changed the seam in no way at all. Neither `Rules`
nor `Playable` has a commit against it from any of them, and Warband went six days before it
asked for anything.

EndTimes is the ninth and the first from *outside* the repository, built against the packages rather
than beside the sources. That it could ask for something is the point of packaging them; that it
asked for two fields is the answer worth keeping.

| | Game | What it added to the seam |
| --- | --- | --- |
| 2026-08-06 | **Turncoats** | `Rules` — all seven members. The extraction itself |
| 2026-08-07 | **Noughts and crosses** | `Playable` — all twenty. The whole reading half |
| 2026-08-12 | **Diplomacy** | *nothing* |
| 2026-08-14 | **Compile** | *nothing* |
| 2026-08-16 | **Life** | *nothing* |
| 2026-08-17 | **Snake** | `Pulse` — `Every`, `Beat`, `Pressed`; and `Playable.Pulse` |
| 2026-08-20 | **Cascade** | `Pulse.Frames`; `Playable.Rings` |
| 2026-08-23 | **Warband** | *nothing* |
| 2026-08-24 | **EndTimes** | `Playable.Aside`; and `Menu.Choice.Working` |
| 2026-08-24 | **EndTimes** | `Playable.Steering` |
| 2026-08-24 | **EndTimes** | `Margins.Showing`; `Command.Showing`; `Screens.askingOver` |
| 2026-08-27 | **EndTimes** | `Keys.path` for `Keys.standing`; `Keys.draw` in columns |
| 2026-08-29 | **Warband** | `Pulse.Free` |
| 2026-10-11 | **EndTimes** | `Playable.Steering` returns `Keys.Steered`: the page turn and the seal line beside the rows |
| 2026-10-13 | **EndTimes** | `Margins.Curtain`; `Review` and `review <file>` |
| 2026-12-16 | **EndTimes** | `Keys.Steered.Shown` and `Keys.Steered.Points`: a board that shows its own rows, and things on it to point at |
| 2026-12-20 | **EndTimes** | `Keys.Steered.Units` and the `unit` key: the next thing on a board to give orders to |
| 2026-12-21 | **EndTimes** | `Keys.Row.Leaves` and `Keys.leaving`: a row whose list is one choice; `Keys.Answered` carries where to stand after it |

## What each one was for

**Turncoats — `Rules`, at [`fce2f1a`](src/Engine/Rules.fs).** The engine was extracted from this
game, so nothing here was a demand: it is what one game looks like with the game taken out. That
is exactly why it could not be trusted, and why there are six others.

**Noughts and crosses — `Playable`, at `d26c683`.** A second game turned the extraction into a
seam. Everything about how a game is *read* arrived at once: `Read` and `Write` as the two ends of
a typed line, `Says` and `SeenBy` as the two audiences for a notice, `Seat`, `Slots`, `Views`,
`Page`, `Faults`, `Resign`, `Skills` and `Seating`. Written against one game these would have been
Turncoats with the names changed; written against two, they are a seam.

**Snake — `Pulse`, at `fb41c5b`.** The first game that does not wait for anybody, and the one that
looked like it needed something other than a fold. It did not. **A beat is a move**: the game says
what its beat is and how long a table should leave between them, and the tables keep the time.
Nothing about real time reaches the rules, so a record replays beat for beat with no clock
involved and every rule is checked by folding beats by hand. `Pressed` is the other half — a key
stands for a line the game already reads, so nothing can be pressed that could not have been
typed, and a board driven by a keypress is the same game and the same record as one driven by
hand. `Conforms.against` checks that for every game that has a clock.

**Cascade — `Pulse.Frames` and `Playable.Rings`, at `1f5c74a`.** The first board that moves
*between* two beats rather than only on them.

- `Frames` asks for redrawings that are not moves. All that differs between two frames is
  `Margins.Phase`, running from 0 at a beat towards 1 before the next; nothing a frame draws can
  reach the timeline, the record or the rules. A game with nothing moving between beats asks for
  none, which is every game of turns and Snake as well.
- `Rings` reads what the board is sounding off the state after a move rather than out of the
  notices — which is what makes a game taken up from a record sound like the game it was saved
  from, and lets a game say it once for every table rather than once per endpoint.

**EndTimes — `Playable.Aside`, 2026-08-24.** The first game with something to offer that is not a
board. Its players build a summoner — an archetype and six things it brings — before any game is
dealt, keep it between games, and pick it up at the start of one. Every screen the table had was a
screen *of a game in progress*, and there was nowhere for that to live.

The demand is narrow and the answer is deliberately narrower. An `Aside` is a word, two lines of
label, a screen and a line-reader; it holds **no state at all**. Everything the bench remembers,
the game remembers — which is what keeps this one field instead of a type parameter on `Playable`
that seven games with no bench would have had to carry. `Screen` is a function rather than a value
because the screen is redrawn after every line, and a bench that could not show what the last line
did to it would be a bench nobody could work at.

Two things are worth knowing about where it sits.
[`Menu.screen`](src/Table/Playing/Menu.fs) now numbers its rows by where they end up rather than by
hand, because a bench puts a row in the middle of that list and every number after it was otherwise
one out. And [`Play.working`](src/Play/Play.fs) does **not** consult `Menu.choose`: at a bench the
game's words come first, so a bench with a row called `3` opens that row instead of dealing a game
of three. The four words that navigate — `back`, `menu`, `quit`, `exit` — are answered there by
name, so nothing a game does can take them away from a player. `Conforms.against` holds a bench to
that: it may not be opened by a word the menu already answers to, and it may not swallow a line it
did not understand.

**EndTimes — `Playable.Steering`, 2026-08-24.** A second ask from the same game, and the one that
finally joined the two halves of the program that had been steered differently since Snake.

A game on a clock has been steerable since `Pulse.Pressed`: keys do things, Enter opens the prompt.
A game of turns had a board and a `ReadLine`, and the arrow keys that walk every *menu* in the
program did nothing at a board. `Steering` closes that: a game hands back a `Keys.Screen` for where
it stands and the table steers it with the machinery the menus already use, so there is one way of
walking a list in this program rather than two.

It makes the same bargain `Pressed` does, and `Conforms.against` holds it to it at every state the
suite walks through: **a row stands for a line the game already reads**. Nothing can be picked that
could not have been typed, a board driven by the arrow keys writes the same record as one driven by
hand, and `Escape` backs out by sending a line that reads too. Enter with nothing typed takes the
marked row; Enter with a line underway sends the line, so no game can take the prompt away from
anybody.

The board as the table drew it is handed in with the seat it was drawn for, so a game may put it
above its rows, replace it, or ignore it — the table has already chosen the view and the margins,
and the seam does not second-guess either. The one thing `Play.loop` now carries across a move is
where the mark had got to: every line rebuilds the screen from the state it left behind, and a mark
that went back to the top each time would make walking one row through its choices impossible.

**EndTimes — `Margins.Showing`, 2026-08-24.** Not the seam, but next to it: a game with eight
screens and a tab bar needed somewhere to keep *which one this console is looking at*.

It could not go in the game's state - it is not part of the game, would ride into the record, and
would be the same for everybody at a shared keyboard. It could not go in a mutable of the game's
own either, for the last of those reasons. Where it belongs is beside the three switches the table
has carried per console since there were margins: `Notes`, `Commands`, `Logged` - and now one word
that the table neither knows nor asks the meaning of. `Command.Showing` is how a game asks for it,
and it is never read from a typed line here: `Playable.Read` decides which words mean it, because
the table has no idea what screens a game has or what they are called.

`Screens.askingOver` came with it. A board that is drawn and then steered has to go up **as its
view drew it** - handing an already-painted board back to `Says` throws it away, because what a
rich board is made of is escapes rather than markup and the second pass eats them. Menus have
nothing drawn for them and go through `asking`, which is the same function passing "".

**EndTimes — `Keys.path`, 2026-08-27.** Not the seam either, and no member moved: this is a bug in
how the table remembered where somebody was standing, found by a game with lists two deep.

A place used to be a row on the *first* screen. Walk into a list a row opens, take something on it,
and the answer handed back was the outermost row - so the next frame put whoever took it back at the
top of the first list. For a list you take one thing off and leave, that reads as finishing. For a
list of things to tick it is unusable: EndTimes builds a summoner off a catalogue of nine, and every
tick threw the player out of the catalogue. A place is now the way down to it - which row of the
first screen, which row of the screen that opens, and so on - and `standing` walks that path down
whatever screens the game built this time. It has to be a path rather than the screens themselves,
because a game builds its screens afresh every time it is asked and the ones somebody walked down
are stale by the moment they are wanted again. Where the screens no longer go that deep, it stops
where they do.

`Keys.draw` learned columns in the same breath, and takes the width to draw into. A row with
something to say beside it is a line of prose and keeps its own line; a screen of nothing but names
is a list of names, and a list of names is read in columns, down one and then down the next. A
dozen short rows drawn one to a line is a dozen lines of a window that had a board to show.

`Conforms` grew with it: the contract now walks every row *anywhere* under a steered screen rather
than the first list only, and accepts any line the game reads rather than only a move - a row that
opens one of the game's own screens is still a row standing for something somebody could have typed.

**Warband — `Pulse.Free`, 2026-08-29.** The first game that is on a clock and takes turns at the
same time, and the seam had no word for that. A table over a network held the turn only at a game
with no pulse, so at a hosted Warband either console could muster into the other squad, and a
`resign` from the wrong keyboard walked the wrong squad away — the acting half of the question the
muster asks, where `SeenBy` had only ever answered the hiding half. `Free` is a game's answer, from
where it stands, to whether the clock has freed every seat to speak. Snake, Life and Cascade say yes
at every state, since a line at those boards is a steer and the beat is what moves the game; Warband
says no through the muster and yes once the battle is running, when nothing is asked of anybody. The
lobby asks it before every move and holds the turn where it says no, exactly as it does at a game of
turns. It is a function of the state rather than a flag because the answer changes as the game goes
on, and a member rather than something read off `Rules.Active` because at a clocked game `Active` is
who the board is drawn for — which Warband had already found is not the same question.
`Conforms.against` asks it at every state a suite walks through, so a pulse that cannot answer never
reaches a table. The seatless `resign` at a four-player clocked Snake is the same shape of gap and is
left where it is, pinned in `snake.fsx`: closing it needs `Resign` to carry a seat, which is a
different change.

**EndTimes — `Playable.Steering` returns `Keys.Steered`, 2026-10-11.** The same member asked for a
second time, and the first change to the seam that changed a member's type rather than adding one.
Steering went over to seven letters a player may move — two to walk the list, two to turn the marked
row, two to turn the page and one to seal the turn — and the last three answer facts the table had
never been told: what *the page* is at a board that has several, and what line *sealing the turn*
sends. EndTimes had been faking the first by hanging the same page turn on every row of its board,
which used up every row's own turning and stopped working inside any list a row opened.

A page and a seal are facts about the whole board, not about one list on it, so they sit beside the
rows rather than on them: `Steering` hands back the outermost `Keys.Screen` with `Pages` and `Seals`
next to it, and the keys that turn the page and seal the turn answer from however deep somebody has
walked. The other way was a field for each on every `Screen`, and the thirty-eight screens built
today, the table's menus and EndTimes' own, would have carried two fields that mean nothing to
nearly all of them — a settings page could have been handed a seal.
The eight games here have no rows to steer, said `None`, and still do, so not one of them changed.
`Conforms.against` holds the two new answers to the rows' bargain: both page turns read as lines the
game reads, and the seal reads as a move, since it is a turn given up and is asked about first. The
letters themselves are not seam. They belong to the keyboard, and are settled on a page of their own
and kept in `settings.txt`.

**EndTimes — `Margins.Curtain`, 2026-10-13.** Not the seam, but next to it, and the same place
`Showing` went: a game that keeps things from its players needed to be asked, once in a while, to
keep nothing back. Its owner wanted to look over a game put down - a turn or a move at a time,
either as everybody with nothing hidden, or as one seat with only what that seat was shown then.

Taking a record up could not do it. That puts the game back on a live table, where a machine
answers, `undo` is a move, the record is written again on the way out, and the board is drawn for
whoever is to play. A `Review` is a value of its own beside `Solo` rather than a mode of it: every
position the record passed through, worked out once by the same fold that takes a game up, and
where it stands and through whose eyes. It reaches no `Solo`, no machine and no file, so it is
read-only because there is nothing in it that could write, not because something remembers to
check. The list of what each turn held is the table's own, built from the journal: through a
seat's eyes it shows that seat's orders and only what it was told of anybody else's, worded by
`SeenBy` - which the table had never called for itself before.

What only a game can do is lift its own curtain. `Curtain` is the one word for asking - `Hanging`
or `Lifted` - and it rides in the margins for the reasons `Showing` does: it is per console, and it
never reaches the model or the record. Only a review looking as everyone lifts it; no typed line
can. A member on `Playable` was the other way, and every game would have had to answer it,
including the ones with nothing to hide. A seat that meant everyone was a third, and failed
silently: a game that did not know the number would draw somebody's private board under a heading
saying "everyone". A game that ignores the curtain draws the board it always draws, which for a
game with nothing hidden is the right one, and `Conforms.against` draws every view with it lifted,
for every seat at every state, so no game can throw on it or draw nothing.

**EndTimes — `Keys.Steered.Shown` and `Points`, 2026-12-16.** Not a new member, two new fields on
the answer `Steering` already gives. EndTimes was redrawn as one screen: the map, a panel about
whatever the player is looking at, and the actions on that thing drawn in the panel with their
digits. A list of every order under the board, walked with a mark, was the clutter the redesign was
for, so the table had to be able to *not* draw one. `Shown` says the board already shows its rows:
the terminal lists nothing under it and a browser adds no panel, while the digits still pick, Enter
asks to seal, and Escape sends the screen's own way out.

`Points` are what is left of walking a list once there is no list: the things on the board a player
may point at, each with where it is drawn and the line that points at it. The letters that walked
the mark now move between them, up and down to the nearest row that way and left and right along
one, and moving sends the line. A game reads that line as a change of what the console is showing,
the job `Showing` already does, so pointing needs no state of the table's own, reaches neither the
model nor the record, and a browser does it with the same lines by tapping. The eight games here
still say `None` and nothing of theirs changed.

**EndTimes — `Keys.Steered.Units` and the `unit` key, 2026-12-20.** A side in EndTimes is more
than one thing to give orders to: the summoner, and what they called. A turn is an order for each,
and the player asked to give them the way a 4X game does, one unit and then the next. Which unit
the board is about is the game's, carried in `Showing` like what is pointed at, so the table needs
only a key that sends the line saying the next one: `Units`, and a tenth key in the keymap, `f`.
A browser gets a *next unit* button beside the page turn. A game that says `None` gets neither.

**EndTimes — `Keys.Row.Leaves`, 2026-12-21.** EndTimes stacks its orders in lists, one a kind of
order: *Search* opens what to search for, *Call* the summons that would come. Picking from one was
left standing in it, which is right for a list of things to tick and wrong for a list of choices,
where the next key was a second order written over the first. A row now says whether taking it
goes back out to the board, and the browser shuts every `<details>` it was picked from. Mending it
turned up a bug any game could meet: a digit took its row without moving the mark, and the way back
was worked out from before the key, so the board came back on whatever list the mark had been left
on. `Keys.Answered` now carries the standing the key left, and a match on it takes a second field.
## What the four quiet games did instead

They are the evidence, so what they found is worth as much as what they changed.

**Diplomacy** — seven seats, no chance at all, orders written in secret by everybody at once, a
year of three kinds of phase, and a board no picture can show all of. It needed no new seam
member. What it did find is that the engine's idea of *what one move can say* was looser than two
games suggested: one phase resolving produces twenty notices where the others produce one or two.
Nothing broke — `Model.LogDepth` truncates and the journal keeps the rest — but it is worth
knowing.

**Compile** — a deck rather than a board, and three games in a row: a draft, a laying-out, then
play, with different moves and three senses of whose turn it is. It went in a piece at a time over
many commits, which makes it the honest test of the other claim this repository makes: that a game
can be *added to* rather than only added, without anything above it moving. Nothing did.

**Life** — one seat, no opponent, nothing to win, no ending, and a position that changes because a
rule says so rather than because anybody chose it. It got the timeline, the record, the replay,
the menu, the command line, the wire and all three screens for nothing. What it turned up was
three places where code right for four games had never been handed a *one*: "1 players" in the
list of games, a clause about machines at a game with none, and a block that loses its name.


**Warband** — the first game that is **hidden and on a clock at once**, which was the only thing
about it worth doubting. Turncoats and Diplomacy keep things back but wait for everybody; Life,
Snake and Cascade beat on their own but hide nothing. Putting the two together asks a question
neither half had been asked: a table with a `Pulse` lets any console speak whenever it likes
(`Lobby` only enforces whose turn it is at a game *without* one), so a game that hides something
cannot lean on the turn order to keep it hidden. It does not have to — `SeenBy` and the per-seat
board were already the whole of the curtain, and the lobby draws every console its own seat's board
either way. Nothing moved - for six days, until the acting half of the same question did, and
  `Pulse.Free` is the row above.

Two things it found that are worth writing down and are not seam:

- **A game's state may not have a field called `Phase`.** `Margins` has one, and F# resolves a
  field on an un-annotated value by name alone, so half of `Render` silently retyped itself. It is
  the same trap `Margins.Logged` was named around, and the second time it has been sprung —
  `Model.Log`, and now this.
- **`Rules.Active` is read by more things than "whose turn is it".** One keyboard draws the board
  for whoever is active, so a game that names a different seat every beat turns the board over
  under the person reading it. Naming the side about to swing was tried and taken out again; the
  cost of the plain answer is that nothing can be given up mid-battle, which for this game turns
  out to be right anyway. [`Rules/Session.fs`](src/Games/Warband/Rules/Session.fs) says so where
  somebody would go looking.

## Things that changed near the seam without changing it

- **`Field` and `Speck`** (Cascade). `Walled` puts a wall round every cell, which is right for
  nine squares and unreadable at two hundred and fifty-six. A field is a glyph a cell, and each
  cell carries a **mood** — a bare word for what it is *doing* rather than what it is. A terminal
  ignores moods; a page turns them into classes. Reading vocabulary, not seam.
- **A move that changes nothing is not written down** (Cascade, in `Update.make`). A clock beating
  over a board at rest used to leave a line in the record every beat. Now a game nobody has
  touched has an empty record, and a board at rest is not sent down every wire in the house twice
  a second.
- **`Playable.opening`** (`ed699a6`). A helper, not a member: the menu and the command line both
  have to open a game the way it was left, and two answers to that would be two defaults.
- **`View.Within`** (EndTimes, 2026-12-22). A field on `View`, which `Readers.views` fills in, so no
  game built on it writes anything. A board joined from another machine is drawn at the table and
  read in a window the table cannot see, and EndTimes at 112 columns was shredded in one of 80. The
  console says how wide it is and the table draws it that view. `None` is an answer: Turncoats draws
  its own views and they are as wide as they are.
- **The record's `format` line** (2026-08-23). Not asked for by a game — asked for by the engine
  being packaged and versioned apart from the games built on it, so a record written by one
  version will be read by another.
- **Helpers for what every game was writing for itself** (2026-08-29). None a member, all found by
  reading eight games side by side: `Playable.seating` builds a game's `Seating` from its skills, its
  rival and what it plays, where six games had the same dozen lines; `Scene.seated` marks the reader's
  own seat, where all eight wrote " (you)"; `Commands.verbs`, `restart` and `resign` describe the
  table's own words once, where every commands box described them in its own way and `quit` was
  already said three ways; `Common.Grid` is the board of lettered cells that Life, Snake and Cascade
  each carried a copy of, and `Common.Notch` the clock's nine notches that the same three each wound
  in their own six arms. `Common.Cascade` became `Tiebreak`, the game of that name having arrived
  after it.

## Keeping this honest

A change to `Rules`, `Playable` or `Pulse` gets a row in the table above and a paragraph saying
which game demanded it and what breaks without it. If no game demanded it, that is worth writing
down too — and worth a second look, because a seam that grows without a game asking is a seam
growing towards one game's idea of what a game is.

The other half of holding the line is [`tests/Conforms.fsx`](tests/Conforms.fsx), which is the
contract all thirty-four members are checked against, for every game, on every run.
