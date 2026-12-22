#load "Cascading.fsx"
#load "Conforms.fsx"

open System
open System.Text.RegularExpressions
open Prototyping.Common
open Prototyping.Engine
open Prototyping.Table
open Prototyping.Cascade
open Checks
open Cascading

let private rules = cascade.Rules

let private at (name: string) = Board.read name |> Option.get


/// The legend across the top of the board, which is the column letters with the one the hand is
/// resting in put into capitals - so it is looked for without regard to case.
let private hasLegend (text: string) =
    text.ToLowerInvariant().Contains Board.letters

/// A command as the line that would have made it. A `Command` is not something two of which may
/// be compared - it carries a move, and nothing about a game says a move can be.
let private reads typed = Conforms.readsAs cascade typed

let private sends move = Ok(Words.command (Make move))


// === The board it is played on ===

report "the board hangs together" [] cascade.Faults

report "it is two hundred and fifty-six cells" 256 (List.length Board.all)

report
    "a cell whose name does not read back"
    []
    (Board.all |> List.filter (fun cell -> Board.read (Board.name cell) <> Some cell))

report "the columns run a to p" "abcdefghijklmnop" Board.letters

report "and nothing off the board is on it" false (Board.holds (at "a17") || Board.holds { Row = 1; Column = 0 })

report
    "four quarter turns bring every facing back"
    []
    (Facing.all
     |> List.filter (fun f -> f |> Facing.turned |> Facing.turned |> Facing.turned |> Facing.turned <> f))

report "and no single one does" [] (Facing.all |> List.filter (fun f -> Facing.turned f = f))

report "every facing is two arms" [ 2; 2; 2; 2 ] (Facing.all |> List.map (Facing.arms >> List.length))

report
    "and every way out of a cell is an arm of exactly two of the four - which is the odds a cascade runs on"
    [ 2; 2; 2; 2 ]
    (Way.all
     |> List.map (fun way -> Facing.all |> List.filter (Facing.reaches way) |> List.length))

report
    "the shapes watched for are sixteen rows, sixteen columns and two hundred and twenty-five squares"
    257
    (List.length Shape.all)

report
    "and not one of them stands off the board"
    []
    (Shape.all
     |> List.filter (fun shape -> Shape.cells shape |> List.exists (Board.holds >> not)))

report "a rank is a whole row" 16 (List.length (Shape.cells (Rank 3)))

report
    "a square is four cells"
    [ at "c3"; at "d3"; at "c4"; at "d4" ]
    (Shape.cells (Square(at "c3")) |> List.sortBy (fun c -> c.Row, c.Column))


// === The rule, on a board laid out by hand ===
//
// A board where every cell faces the same way is the whole rule in one picture. Every cell here
// is up-and-right, so a cell that turns becomes right-and-down; its arm east finds a cell facing
// up-and-right, which has no arm west and is not reaching back, and its arm south finds one whose
// arm north is. So a touch marches straight down its column, one cell a wave, and stops at the
// bottom edge because an arm pointing off the board reaches nothing.

let private laid facing =
    let cells =
        Board.all
        |> List.fold
            (fun cells cell ->
                Map.add
                    cell
                    { Facing = facing
                      Turned = 0
                      Landed = 0 }
                    cells)
            Map.empty

    InPlay
        { Session.play (Session.dealt 0UL) with
            Cells = cells }

let private facing name what session =
    let play = Session.play session

    InPlay
        { play with
            Cells =
                Map.add
                    (at name)
                    { Facing = what
                      Turned = 0
                      Landed = 0 }
                    play.Cells }

let private asked move session =
    Turn.asked move session |> fst |> Option.defaultValue session

let private told move session = Turn.asked move session |> snd

let rec private toRest guard session =
    if Session.atRest (Session.play session) || guard > Session.MostWaves + 5 then
        session
    else
        toRest (guard + 1) (asked Beat session)

let private run session =
    (Session.play session).Run |> Option.defaultValue (Session.opened (at "a1"))

let private uniform = laid UpRight

let private marched = uniform |> asked (Touch(at "a1")) |> toRest 0

report "a touch on a board facing all one way marches down its column" 16 (run marched).Rotations

report "a wave a cell, and no two at once" 16 (run marched).Waves

report "and every cell in that column turned" 16 (Set.count (run marched).Rotated)

report "which is a whole column, and it is counted as one" [ File 1 ] (run marched).Made

report "a column is a line rather than a square" (1, 0) (Session.lines (run marched).Made, Session.squares (run marched).Made)

report "the cell touched has turned a quarter to the right" RightDown (Session.facing (at "a1") (Session.play marched))

report "and so has the one at the bottom the cascade reached" RightDown (Session.facing (at "a16") (Session.play marched))

report "while the column beside it was never touched" UpRight (Session.facing (at "b1") (Session.play marched))

report
    "a touch further down marches a shorter way, and completes nothing"
    (9, [])
    (let short = uniform |> asked (Touch(at "h8")) |> toRest 0
     (run short).Rotations, (run short).Made)


// === Two at once, and a cell set off a second time ===
//
// One cell of the uniform board is turned round to face down-and-left, which gives it an arm west
// for the cell beside it to find. Touching that cell now sets off two at once - the one below it
// and the one beside it - and what the one beside it lands facing reaches back to where it came
// from, so the cell that started the whole thing is set turning again.

let private forked = uniform |> facing "b1" DownLeft

let private wave n session =
    let rec beating count session =
        if count >= n then session else beating (count + 1) (asked Beat session)

    beating 0 session

let private started = forked |> asked (Touch(at "a1"))

report "the touch sets one cell turning" (set [ at "a1" ]) (Session.play started).Turning

report "and nothing has turned yet - a touch is not a turn" 0 (run started).Rotations

report
    "the first wave lands it and sets off two, which turn together"
    (set [ at "a2"; at "b1" ])
    (Session.play (wave 1 started)).Turning

report "both of them land on the same beat" 3 (run (wave 2 started)).Rotations

report
    "and the one beside it now reaches back, so the cell that started it turns again"
    true
    (Set.contains (at "a1") (Session.play (wave 2 started)).Turning)

report
    "a cell may go round more than once, and the count says how many turns rather than how many cells"
    true
    (let settled = forked |> asked (Touch(at "a1")) |> toRest 0
     (run settled).Rotations > Set.count (run settled).Rotated)

report
    "a cell that has been round twice has been counted twice"
    2
    (Session.standing (at "a1") (Session.play (wave 3 started))).Turned


// === What may be touched, and when ===

report "nothing may be touched while anything is turning" [ Refused(StillTurning 1) ] (told (Touch(at "p16")) started)

report
    "and the board does not move for the asking"
    (Session.play started).Cells
    (Session.play (asked (Touch(at "p16")) started)).Cells

report
    "once it comes to rest it may be touched again"
    true
    (match told (Touch(at "p16")) (toRest 0 started) with
     | [ Happened(Touched _) ] -> true
     | _ -> false)

report
    "a cell off the board is refused rather than reached for"
    [ Refused(NoSuchCell { Row = 40; Column = 1 }) ]
    (told (Touch { Row = 40; Column = 1 }) uniform)

report "a board is worth twelve touches" 12 Session.Touches

report
    "and when they are spent the game is over"
    true
    (let rec spending session =
        let play = Session.play session

        if Session.isOver session then true
        elif play.Left = 0 && Session.atRest play then false
        else spending (session |> asked (Touch(at "h8")) |> toRest 0)

     spending uniform)

report
    "the last touch is what ends it, not the beat after"
    true
    (let rec spending count session =
        if count = 0 then
            Session.isOver session
        else
            spending (count - 1) (session |> asked (Touch(at "a1")) |> toRest 0)

     spending Session.Touches uniform)

report "a touch too many is refused" [ Refused NoneLeft ] (told (Touch(at "a1")) (InPlay { Session.play uniform with Left = 0 }))

report
    "giving up spends what is left and says so"
    (true, Some GaveUp)
    (let given = uniform |> asked Resign
     Session.isOver given, Session.ending given)


// === The clock ===

report "a beat over a board with nothing turning takes nothing and says nothing" (None, []) (Turn.asked Beat uniform)

report "the notch a board is dealt on is the half second the rules are written in" 500 (Session.quarter Notch.Ordinary)

report "the fastest notch is a tenth of that" 100 (Session.quarter Notch.Fastest)

report "winding it up says what a quarter turn now takes" [ Happened(Wound 6) ] (told (Wind Winding.Faster) uniform)

report
    "and winding past the end does nothing at all"
    (None, [])
    (Turn.asked
        (Wind Winding.Faster)
        (InPlay
            { Session.play uniform with
                Speed = Notch.Fastest }))

report "a speed the notches do not run to is refused" [ Refused(NoSuchSpeed 12) ] (told (Wind(Winding.Speed 12)) uniform)

report
    "a cascade that will not stop is stopped"
    (true, true)
    (let held =
        InPlay
            { Session.play uniform with
                Turning = set [ at "a1" ]
                Run =
                    Some
                        { Session.opened (at "a1") with
                            Waves = Session.MostWaves - 1 } }

     let beaten = asked Beat held
     (run beaten).Halted, Session.atRest (Session.play beaten))


// === Through the engine: the record, and taking it back ===

let private dealt = Update.start rules 1 0UL |> Result.toOption |> Option.get

let private played moves =
    moves
    |> List.fold (fun model move -> Update.update rules (Make move) model) dealt

report "the deal is the first touch" 1 (rules.Turn(Model.state dealt))

report "the same seed is the same board" (Session.play (Session.dealt 42UL)).Cells (Session.play (Session.dealt 42UL)).Cells

report
    "and a different seed is a different one"
    false
    ((Session.play (Session.dealt 42UL)).Cells = (Session.play (Session.dealt 43UL)).Cells)

report "a board nobody has touched has an empty record" true (Journal.isEmpty dealt.Journal)

report
    "and beating a hundred times over one leaves it empty, because none of those beats happened"
    true
    (Journal.isEmpty (played (List.replicate 100 Beat)).Journal)

report "a touch is written down" 1 (Journal.length (played [ Touch(at "h8") ]).Journal)

report "and so is every beat that landed a wave" 3 (Journal.length (played [ Touch(at "h8"); Beat; Beat ]).Journal)

report
    "but a refused touch is written down too, because the game had something to say about it"
    3
    (Journal.length (played [ Touch(at "h8"); Beat; Touch(at "a1") ]).Journal)

report
    "undo walks back a wave at a time"
    1
    (let two = played [ Touch(at "a1"); Beat; Beat ]
     let back = Update.update rules Undo two
     Timeline.movesMade two.Timeline - Timeline.movesMade back.Timeline)

report
    "and a game replays off its record exactly"
    true
    (let game =
        played [ Touch(at "a1"); Beat; Beat; Wind Winding.Faster; Touch(at "p16") ]

     match Update.replay rules 1 0UL (Journal.moves game.Journal) with
     | Ok again -> Model.state again = Model.state game
     | Error _ -> false)

report "there is one seat" 1 (rules.Seats(Model.state dealt))

report "and the game is always standing at it" (Seat.at 1) (rules.Active(Model.state dealt))

report "and there is no machine to sit in it" [] cascade.Skills


// === What it sounds like ===

report "a board at rest makes no sound" [] (cascade.Rings uniform)

report "a wave landing taps" [ Tap ] (cascade.Rings(wave 1 started))

report
    "a cascade coming to rest hands the board back, which is a sound of its own"
    [ Ready ]
    (cascade.Rings(toRest 0 (uniform |> asked (Touch(at "h8")))))

report
    "and a wave that completed a whole column and came to rest on the same beat says both"
    [ Fanfare; Ready ]
    (cascade.Rings(toRest 0 (uniform |> asked (Touch(at "a1")))))

// A square comes up on half of all cascades and several times over in a long one; a whole row or
// column is rarer by a factor of ten. They are told apart so that the common one can take the
// sound that comes often and the rare one the sound that does not.
let private completing shapes =
    let rotated = shapes |> List.collect Shape.cells |> Set.ofList

    InPlay
        { Session.play uniform with
            Turning = set [ at "p16" ]
            Run =
                Some
                    { Session.opened (at "p16") with
                        Rotated = Set.remove (at "p16") rotated } }
    |> asked Beat

report
    "a square is heard as the common sound and a whole row or column as the rare one"
    (true, true)
    (cascade.Rings(completing [ Square(at "c3") ]) |> List.contains Chime,
     cascade.Rings(completing [ Rank 5 ]) |> List.contains Fanfare)

report "and a touch itself is silent - nothing has moved yet" [] (cascade.Rings started)

// A sound belongs to the move that made it. Left lying in the state it is read again by the next
// move, and the next - which is how moving the hand about a board that had just come to rest
// rang the chime every time it moved.
let private rested = toRest 0 (uniform |> asked (Touch(at "h8")))

report "a board that has just come to rest is sounding" [ Ready ] (cascade.Rings rested)

report
    "and every other move there is leaves it quiet again"
    []
    ([ Point North
       Point South
       Point East
       Point West
       Wind Winding.Faster
       Wind Winding.Slower
       Wind(Winding.Speed 3)
       Touch(at "c3")
       Press ]
     |> List.collect (fun move -> cascade.Rings(asked move rested)))

report
    "and so does a beat, which carries the board's own flashing along and says nothing itself"
    []
    (cascade.Rings(asked Beat rested))

report
    "a board that has come to rest is still showing something, and goes on beating until it has finished"
    (true, false)
    (let rec beating count session =
        if count > 20 || not (Session.settling (Session.play session)) then
            session, count
        else
            beating (count + 1) (asked Beat session)

     let finished, count = beating 0 rested
     count > 0, Session.settling (Session.play finished))

report
    "and once it has, a beat takes nothing and says nothing again"
    (None, [])
    (let rec beating count session =
        if count > 20 || not (Session.settling (Session.play session)) then
            session
        else
            beating (count + 1) (asked Beat session)

     Turn.asked Beat (beating 0 rested))


// === How it is drawn ===


let private rich =
    cascade.Views standard |> List.find (fun view -> view.Name = "rich")

let private deep (text: string) = text.Split '\n' |> Array.length

/// A board two long cascades have been run over: the log is full and the board is well worn.
let private busy =
    played (
        [ Touch(at "a1") ]
        @ List.replicate 40 Beat
        @ [ Touch(at "c3") ]
        @ List.replicate 40 Beat
    )

let private turning = wave 1 started

let private drawn margins session =
    plain.Board
        margins
        (Seat.at 1)
        (Update.start rules 1 0UL
         |> Result.toOption
         |> Option.get
         |> fun model ->
             { model with
                 Timeline = Timeline.ofDeal session })

report "the board is drawn with a legend across the top" true (drawn Margins.all uniform |> hasLegend)

report
    "and every row of it"
    true
    ([ 1..16 ]
     |> List.forall (fun row -> drawn Margins.all uniform |> mentions $"{row} "))

report "a cell as it was dealt is drawn light" true (drawn Margins.all uniform |> mentions "└└└")

report
    "a cell that has been round five times is drawn heavier, which is what a terminal with no colour has"
    true
    (let worn =
        InPlay
            { Session.play uniform with
                Cells =
                    Map.add
                        (at "a1")
                        { Facing = UpRight
                          Turned = 5
                          Landed = 0 }
                        (Session.play uniform).Cells }

     drawn Margins.all worn |> mentions "╰")

report
    "a turning cell is drawn three ways across a beat, and the phase is what picks between them"
    3
    ([ 0.0; 0.4; 0.8 ]
     |> List.map (fun phase -> drawn (Margins.through phase Margins.all) turning)
     |> List.distinct
     |> List.length)

report
    "a board with nothing turning on it is drawn the same however far through a beat it is"
    1
    ([ 0.0; 0.4; 0.8 ]
     |> List.map (fun phase -> drawn (Margins.through phase Margins.all) uniform)
     |> List.distinct
     |> List.length)

report "the notes can be turned off" false (drawn Margins.none uniform |> mentions Render.Notes.board)

report "and the count is drawn either way" true (drawn Margins.none uniform |> mentions "Turns")

for view in cascade.Views standard do
    report
        $"the {view.Name} view draws a board, a count and a log"
        true
        (let board =
            seen (view.Board Margins.all (Seat.at 1) (Update.start rules 1 0UL |> Result.toOption |> Option.get))

         [ Render.Blocks.board; Render.Blocks.count; Render.Blocks.log ]
         |> List.forall (fun block -> board.ToLowerInvariant() |> mentions (block.ToLowerInvariant())))


// === The page ===

let private page = Page.page cascade.Page standard

let private model session =
    Update.start rules 1 0UL
    |> Result.toOption
    |> Option.get
    |> fun m ->
        { m with
            Timeline = Timeline.ofDeal session }

let private paged margins session =
    asPage.Board margins (Seat.at 1) (model session)

// The states the contract never reaches - a board at rest, one with a cascade running, a cell asked
// about, a record with a beat in it; the rest of what a page is sent is held for every game in
// `Conforms`.
Conforms.patched
    [ "board", Page.Screen, paged Margins.all uniform
      "board with a cascade running", Page.Screen, paged Margins.all turning
      "board with the notes off", Page.Screen, paged Margins.none uniform
      "the record", Page.Told, asPage.History (Seat.at 1) (played [ Touch(at "a1"); Beat ])
      "an answer", Page.Told, asPage.Answer (Seat.at 1) "a1" (model uniform) ]

report "the page carries a stylesheet that knows how to turn a cell" true (page |> mentions "@keyframes turning")

report "and one that runs a light along a shape" true (page |> mentions "@keyframes lit")

report
    "and a notch for every speed the game has"
    true
    ([ Notch.Slowest .. Notch.Fastest ]
     |> List.forall (fun n -> page |> mentions $".speck.pace-{n} "))

report "and it stops moving for a reader who asked for that" true (page |> mentions "prefers-reduced-motion")

report
    "a turning cell on the page carries the mood the sheet animates"
    true
    (paged Margins.all turning |> mentions "class=\"speck turning")

report
    "and the notch it is turning at, so winding the clock winds the animation"
    true
    (paged Margins.all turning |> mentions $"pace-{Notch.Ordinary}")

report "a board at rest carries no turning cell at all" false (paged Margins.all uniform |> mentions "speck turning")

report "a cell that has just landed says so, for the page to flash" true (paged Margins.all (wave 2 started) |> mentions "landed")

report
    "and a shape that has come up lights its cells in order, so the light travels"
    true
    (let lit = toRest 0 (uniform |> asked (Touch(at "a1")))
     let drawn = paged Margins.all lit
     drawn |> mentions "lit-0" && drawn |> mentions "speck lit")


let private buttons = Conforms.posted (paged Margins.all uniform)

report
    "the board offers buttons for the hand, a touch, a question, the clock, the two boxes and another deal"
    [ "press"
      "f7"
      "why f7"
      "faster"
      "slower"
      "mute"
      "log"
      "undo"
      "restart" ]
    buttons

report
    "and every one of them types a line the program takes"
    []
    (buttons
     |> List.filter (fun line ->
         match reads line with
         | Ok "nothing"
         | Error _ -> true
         | Ok _ -> false))

report
    "every key the page sends is a line this game reads"
    []
    (cascade.Page.Keys
     |> List.map snd
     |> List.filter (fun line -> Result.isError (reads line)))


// === The hand ===

report "the hand is dealt in the middle of the board" (at "h8") (Session.play (Session.dealt 0UL)).At

report
    "and there is somewhere for it to go every way from there"
    []
    (Way.all
     |> List.filter (fun way -> Session.pushed way (Session.play (Session.dealt 0UL)) = (Session.play (Session.dealt 0UL)).At))

report "pushing it moves it one cell" (at "h7") (Session.play (asked (Point North) (Session.dealt 0UL))).At

report
    "and pushing it off the edge does not move it, and is not written down either"
    (None, [])
    (let corner =
        InPlay
            { Session.play (Session.dealt 0UL) with
                At = at "a1" }

     Turn.asked (Point North) corner)

report "pressing is touching whatever it is resting on" [ Happened(Touched(at "h8")) ] (told Press (Session.dealt 0UL))

report "and it is refused for the same reasons a touch by name is" [ Refused(StillTurning 1) ] (told Press started)

report
    "moving the hand says nothing, so a board nudged about has an empty log"
    []
    (let walked = played [ Point North; Point West; Point West ]
     walked.Log)

report
    "but it is in the record, so a board taken up from one comes back with the hand where it was left"
    (at "f7")
    (let walked = played [ Point North; Point West; Point West ]

     match Update.replay rules 1 0UL (Journal.moves walked.Journal) with
     | Ok again -> (Session.play (Model.state again)).At
     | Error _ -> at "a1")

report
    "the hand is marked on the edges of the board rather than in it, so no cell loses its glyph"
    (true, true)
    (let drawn =
        seen (rich.Board Margins.none (Seat.at 1) (played [ Point North; Point West; Point West ]))

     drawn |> mentions "abcdeFghijklmnop",
     deep drawn > 1
     && (drawn.Split '\n' |> Array.exists (fun line -> line.Contains "> 7")))

report
    "and the page is told where it is instead, since it can ring a cell without taking anything from it"
    true
    (paged Margins.all (Session.dealt 0UL) |> mentions "at")


// === What it says ===

report "a bare cell is a touch" (sends (Touch(at "f7"))) (reads "f7")

report "and so is one said the long way" (sends (Touch(at "f7"))) (reads "touch f7")

report "a question about a cell is a question" (Ok "asking f7") (reads "why f7")

report "the clock is wound by name" (sends (Wind Winding.Faster)) (reads "faster")

report "and by sign" (sends (Wind Winding.Slower)) (reads "-")

report "a notch is said outright" (sends (Wind(Winding.Speed 7))) (reads "speed 7")

report "a word that is not a cell is turned away" true (Result.isError (reads "zz"))

report
    "a cell off the board is a move, so the rules refuse it and the refusal is written down"
    (Ok "a17", 1)
    (reads "a17", Journal.length (played [ Touch(at "a17") ]).Journal)

report
    "every move the game has is written as a line the game reads back"
    []
    ([ Touch(at "f7")
       Point North
       Point East
       Point South
       Point West
       Press
       Beat
       Wind Winding.Faster
       Wind Winding.Slower
       Wind(Winding.Speed 7)
       Resign ]
     |> List.map (fun move -> move, Words.command (Make move))
     |> List.filter (fun (move, line) -> reads line <> Ok(Words.command (Make move))))

report
    "and every notice the game can make has words"
    []
    ([ Happened(Touched(at "a1"))
       Happened(CameUp(Rank 3, 40))
       Happened(CameUp(Square(at "c3"), 40))
       Happened(Settled(Session.opened (at "a1")))
       Happened(Halted(Session.opened (at "a1")))
       Happened(Wound 7)
       Happened(GaveIn 3)
       Happened(GameEnded Session.fresh)
       Refused(StillTurning 4)
       Refused NoneLeft
       Refused(NoSuchCell(at "a1"))
       Refused(NoSuchSpeed 12) ]
     |> List.filter (fun notice -> Words.said notice = ""))


// === The clock a terminal keeps ===
//
// A frame is a redrawing rather than a move, and this is the arithmetic that decides when the
// next one is due. It is on the seam rather than in the loop that uses it, so that it can be
// asked the question here without a terminal, a keyboard or half a second of waiting.

let private opened = DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc)

let private next = opened + TimeSpan.FromMilliseconds 600.0

let private waking frames after =
    Pulse.waking frames opened next (opened + TimeSpan.FromMilliseconds(float (after: int)))

report "a game that asks for no frames is woken by the beat and nothing else" next (waking 0 0)

report "and so is one that asks for a single frame, which is the beat itself" next (waking 1 300)

report "six frames over six hundred milliseconds fall a hundred apart" (opened + TimeSpan.FromMilliseconds 100.0) (waking 6 0)

report
    "and what is asked for is the next boundary after now, not the next one in order"
    (opened + TimeSpan.FromMilliseconds 400.0)
    (waking 6 340)

report
    "so a frame that came late does not push the ones behind it late as well"
    (opened + TimeSpan.FromMilliseconds 500.0)
    (waking 6 410)

report "the last frame of a beat is the beat" next (waking 6 540)

report "and a beat already overshot is due at once" next (waking 6 900)

// The bug this pair is here for: the loop wipes the terminal before reading a typed line, and a
// line that left the screen exactly as it was would then not be written at all - leaving the
// player looking at the blank it had been cleared to.
let private written draw =
    let was = Console.Out
    use writer = new System.IO.StringWriter()
    Console.SetOut writer

    try
        draw ()
        writer.ToString()
    finally
        Console.SetOut was

/// What is written the second time the same screen is drawn, the first having been left as `left`
/// says.
let private drawnTwice left =
    let mutable first = Screens.nothing
    written (fun () -> first <- Screens.redrawn Screens.nothing "a\nb\nc") |> ignore
    written (fun () -> Screens.redrawn (left first) "a\nb\nc" |> ignore)

report "a screen identical to the one on the terminal is not written over itself again" true (drawnTwice id = "")

report
    "but in a window made another size it is, the last one being somewhere else on the terminal by then"
    true
    ((drawnTwice (fun first -> { first with Across = first.Across + 1 })).Contains "b")

// Drawn over rather than cleared, so what a line does not reach is what was there before it. The
// colours in a line are letters in the string and nothing on the screen, and counted as columns
// they left the end of the last board showing.
report
    "a line is padded by what is seen of it, and not by the colours in it"
    true
    (let padding (line: string) =
        (written (fun () -> Screens.redrawn Screens.nothing line |> ignore)).TrimEnd('\r', '\n').Length
        - line.Length

     let colours = String.replicate 30 "\027[0m"
     padding "abc" > 0 && padding ("abc" + colours) = padding "abc")

report
    "and nothing is identical to what is on a terminal that has just been cleared"
    false
    (Screens.nothing.Text = "a
b
c")

report "the phase is nought at the beat" 0.0 (Pulse.phase opened next opened)

report "half way through, half" 0.5 (Pulse.phase opened next (opened + TimeSpan.FromMilliseconds 300.0))

report
    "and it never reaches one, so the last frame is the last picture of this turn rather than the first of the next"
    (Render.Pictures - 1)
    (Margins.frame Render.Pictures (Margins.through (Pulse.phase opened next next) Margins.all))

report "a beat with no width to it is all beat and no frame" 0.0 (Pulse.phase opened opened next)

report
    "and every one of the six frames a cascade asks for falls in one of the three pictures"
    [ 0; 0; 1; 1; 2; 2 ]
    ([ 0..5 ]
     |> List.map (fun frame ->
         let now = opened + TimeSpan.FromMilliseconds(100.0 * float frame)
         Margins.frame Render.Pictures (Margins.through (Pulse.phase opened next now) Margins.all)))


// === At a table ===

let private sitting =
    Solo.opened cascade "stamp" (model uniform)
    |> Solo.watching
        "keyboard"
        { Margins = Margins.all
          Hushed = false
          View = plain }
    |> fst

report
    "a table beaten over a board at rest draws nobody, because nothing moved"
    []
    (let _, posts, _ = Solo.beaten sitting
     posts)

report "the log can be put away" (Ok "log off") (reads "log off")

report "and turned the other way, whichever way it was" (Ok "log") (reads "log")

report "and the word for the record itself is no longer the word for the box" (Ok "history") (reads "history")

report
    "a board with the log put away is shorter than one without, and the board itself is untouched"
    (true, true)
    (let showing = { Margins.all with Logged = true }
     let hidden = { Margins.all with Logged = false }

     deep (rich.Board hidden (Seat.at 1) busy) < deep (rich.Board showing (Seat.at 1) busy),
     seen (rich.Board hidden (Seat.at 1) busy) |> hasLegend)

report
    "and the log follows what a player asked for even while the board is moving, which the other two boxes do not"
    (false, true)
    (let watching = { Margins.none with Logged = true }

     seen (rich.Board watching (Seat.at 1) busy) |> mentions Render.Notes.board,
     seen (rich.Board watching (Seat.at 1) busy) |> mentions Render.Blocks.log)

report "the board can be silenced at the table" (Ok "mute") (reads "mute")

report "and by the long way round" (Ok "mute") (reads "sound off")

report "and turned back on" (Ok "unmute") (reads "unmute")

report "and turned the other way, whichever way it was" (Ok "sound") (reads "sound")

report "a sound it cannot be is said so rather than swallowed" true (Result.isError (reads "sound sideways"))

report
    "a muted console is not rung at, and one that is not muted is"
    (1, 0, 1)
    (let rangs table =
        let _, posts, _ = Solo.beaten table

        posts
        |> List.filter (fun post ->
            match post.Say with
            | ToPlayer.Rang _ -> true
            | _ -> false)
        |> List.length

     let touched, _, _ = Solo.said (fun () -> "stamp") "keyboard" "a1" sitting
     let muted, _, _ = Solo.said (fun () -> "stamp") "keyboard" "mute" touched
     let back, _, _ = Solo.said (fun () -> "stamp") "keyboard" "sound" muted
     rangs touched, rangs muted, rangs back)

report
    "a terminal keeps its one bell for the three that come rarely, and the two that come often go unrung"
    [ false; false; true; true; true ]
    (Sound.all |> List.map Sound.worthABell)

report
    "and a sound goes over the wire as itself, so the far end can tell which it was"
    (Sound.all |> List.map Some)
    (Sound.all |> List.map (Sound.word >> Sound.byWord))

report
    "and no two of them are worded the same"
    (List.length Sound.all)
    (Sound.all |> List.map Sound.word |> List.distinct |> List.length)



// === The visual bell ===
//
// What `plain` has instead of hearing the bell: a band of light run down the whole board, marked
// on the row labels so that it shows where there is no colour at all.

let private rung = toRest 0 (uniform |> asked (Touch(at "a1")))

let private banded phase model =
    (plain.Board (Margins.through phase Margins.none) (Seat.at 1) model).Split '\n'
    |> Array.choose (fun line ->
        let trimmed = line.TrimStart()

        if trimmed.StartsWith "*" then Some(trimmed.Substring(1, 2).Trim()) else None)
    |> Array.toList

report "a board that has just been struck says so" true (Session.play rung).Struck.IsSome


report
    "the band shows on the row labels, which is what a reader with no colour has"
    true
    (not (List.isEmpty (banded 0.0 (model rung))))

report "and it travels down the board rather than sitting still" true (banded 0.0 (model rung) <> banded 0.67 (model rung))

report "a board nobody has struck has no band on it at all" [] (banded 0.0 (model uniform))

report
    "the strike runs out, and once it has the board is quiet to look at as well as to listen to"
    (false, [])
    (let rec beating count session =
        if count > 20 || not (Session.settling (Session.play session)) then
            session
        else
            beating (count + 1) (asked Beat session)

     let done' = beating 0 rung
     (Session.play done').Struck.IsSome, banded 0.0 (model done'))


// === Room to watch it in ===

report
    "a board being watched fits a terminal, however long the log has grown"
    true
    (deep (rich.Board Margins.none (Seat.at 1) busy) <= 30)

report
    "and holding it puts the whole log back, along with everything else a held board says"
    true
    (deep (rich.Board Margins.all (Seat.at 1) busy) > deep (rich.Board Margins.none (Seat.at 1) busy))

report
    "the count is beside the board rather than under it, so the board is not walked off the top"
    true
    // Four walls on the line carrying the legend rather than two: the board panel's own pair,
    // and another panel's pair beside it.
    (let drawn = seen (rich.Board Margins.none (Seat.at 1) busy)

     drawn.Split '\n'
     |> Array.exists (fun line -> hasLegend line && (line |> Seq.filter ((=) '│') |> Seq.length) >= 4))


report
    "a table rings for a move that happened and not for one that did not"
    (1, 0, 0, 0)
    (let rangs (_, posts, _) =
        posts
        |> List.filter (fun post ->
            match post.Say with
            | ToPlayer.Rang _ -> true
            | _ -> false)
        |> List.length

     let touched, _, _ = Solo.said (fun () -> "stamp") "keyboard" "a1" sitting

     let rec beating count table =
         if count = 0 then
             table
         else
             let next, _, _ = Solo.beaten table
             beating (count - 1) next

     let settled = beating 40 touched
     let elsewhere, _, _ = Solo.said (fun () -> "stamp") "keyboard" "c3" settled

     rangs (Solo.beaten touched),
     rangs (Solo.beaten settled),
     rangs (Solo.said (fun () -> "stamp") "keyboard" "up" settled),
     rangs (Solo.said (fun () -> "stamp") "keyboard" "a1" elsewhere))

report
    "a table beaten over a cascade draws everybody watching, and rings"
    (1, 1)
    (let touched, _, _ = Solo.said (fun () -> "stamp") "keyboard" "a1" sitting
     let _, posts, _ = Solo.beaten touched

     posts
     |> List.filter (fun post ->
         match post.Say with
         | ToPlayer.Screen _ -> true
         | _ -> false)
     |> List.length,
     posts
     |> List.filter (fun post ->
         match post.Say with
         | ToPlayer.Rang _ -> true
         | _ -> false)
     |> List.length)


// === What the history calls a beat ===

let private labelled moves =
    moves
    |> List.fold (fun m move -> Update.update rules (Make move) m) (model uniform)
    |> fun m -> Journal.entries m.Journal |> List.map (fun entry -> entry.Turn)

report
    "the beats of a cascade carry the touch's own number, and the touch after it the next"
    ([ 1; 1; 1 ], 2)
    (let turns =
        labelled ([ Touch(at "a1") ] @ List.replicate 30 Beat @ [ Touch(at "p16") ])

     List.take 3 turns, List.last turns)


// === How far the light goes ===
//
// A lit shape is drawn a frame at a time for the beats it lingers, and the light along it has to
// reach the far end before the shape goes dark - at a terminal, which draws it from the state,
// as much as on a page, which runs it by stylesheet.

let private lit scene =
    Conforms.everywhere scene
    |> List.collect (function
        | Field(_, rows) ->
            rows
            |> List.mapi (fun index (_, specks) -> index + 1, specks)
            |> List.collect (fun (row, specks) ->
                specks
                |> List.filter (fun speck -> List.contains "lit" speck.Mood)
                |> List.map (fun _ -> row))
        | _ -> [])

let private column = toRest 0 (uniform |> asked (Touch(at "a1")))

let private litRows =
    [ for beat in 0..2 do
          let showing = wave beat column

          for phase in [ 0.0; 0.34; 0.67 ] do
              yield! lit (Render.board (Margins.through phase Margins.none) (Seat.at 1) (model showing)) ]
    |> List.distinct
    |> List.sort

report "the light along a lit column starts at its top" true (List.contains 1 litRows)

report "and reaches its bottom before it goes out" true (List.contains Board.Height litRows)


// === What the colours say they are for ===

report
    "the slot that says it colours the cells the game names is the one the marking paints them with"
    true
    (let named =
        Ink.slots
        |> List.find (fun slot -> slot.Draws.Contains "named in what the game says")

     let found = Regex.Match("a1", List.head Ink.marking.Patterns)
     Ink.marking.Paint standard found = Tint.wrap (Palette.inkOf named.Key standard) "a1")

report
    "the steps of wear are counted the same in the rules, the glyphs and the slots"
    (Session.Steps, Session.Steps)
    (List.length Ink.steps, List.length Ink.worn)

report
    "the page winds the clock with = and _ as well, as the other clocked boards do"
    true
    (let keys = cascade.Page.Keys |> List.map fst
     List.contains "=" keys && List.contains "_" keys)

report
    "the box of what to type next goes with the commands margin, as it does at the other clocked boards"
    false
    (drawn Margins.none uniform |> mentions Render.Blocks.onwards)


// === The seam every game fills in ===

Conforms.against cascade 1 [ "a1"; "beat"; "faster"; "slower"; "press" ]


finish ()
