#r "nuget: FsCheck, 3.3.3"

#load "Whole.fsx"
#load "Holds.fsx"

open System
open FsCheck
open FsCheck.FSharp
open Prototyping.Engine
open Prototyping.Table
open Prototyping.Turncoats
open Harness
open Whole
open Holds


let private certificate =
    let path = IO.Path.Combine(IO.Path.GetTempPath(), "proto-check.pfx")
    IO.File.WriteAllText(path, "not a certificate")
    path

let private launches =
    let players = Gen.choose (Table.MinPlayers, Table.MaxPlayers)

    let seed =
        Gen.oneof [ Gen.constant None; Gen.choose (0, 1_000_000) |> Gen.map (uint64 >> Some) ]

    let address =
        Gen.elements [ "greg-pc"; "192.168.1.9:5000"; "http://localhost:5000/table" ]

    let token = Gen.elements [ None; Some "a1b2c3"; Some "0f9e8d7cb6a5" ]

    let code = Gen.elements [ None; Some "kbd4-9mtx-7rfp" ]

    let table = Gen.elements [ None; Some "kbd4-9mtx-7rfp"; Some "7rfp-kbd4-9mtx" ]

    let path = Gen.elements [ "logs/one.log"; "C:/Games/My Records/last night.log" ]

    let reach =
        Gen.elements
            [ Reach.ajar
              { Reach.ajar with
                  Doorway = Locked "kbd4-9mtx-7rfp" }
              { Reach.ajar with
                  Port = 8443
                  Doorway = Locked "one-two-three" }
              { Reach.ajar with
                  Wrapping = Ahead
                  Address = Some "https://stones.example.org" }
              { Reach.ajar with
                  Wrapping = Kept(certificate, None)
                  Address = Some "stones.example.org" }
              { Reach.ajar with
                  Port = 443
                  Wrapping = Kept(certificate, Some "hunter two") } ]

    let dealing =
        players
        |> Gen.bind (fun players ->
            let seatings =
                [ []; [ "easy" ]; [ "medium"; "hard" ]; [ "hard"; "easy"; "medium" ] ]
                |> List.filter (fun rivals -> List.length rivals <= players - 1)

            Gen.zip seed (Gen.elements seatings)
            |> Gen.map (fun (seed, rivals) -> players, seed, rivals))

    let starting =
        Gen.oneof [ dealing |> Gen.map Start.Dealt; path |> Gen.map Start.Saved ]

    let hosting =
        Gen.oneof
            [ Gen.zip players seed
              |> Gen.map (fun (players, seed) -> Start.Dealt(players, seed, []))
              path |> Gen.map Start.Saved ]

    Gen.oneof
        [ starting |> Gen.map Launch.Play
          Gen.zip starting reach |> Gen.map Launch.Serve
          Gen.zip hosting reach |> Gen.map Launch.Host
          Gen.zip (Gen.zip address token) (Gen.zip code table)
          |> Gen.map (fun ((address, token), (code, table)) -> Launch.Join(address, token, code, table))
          Gen.zip reach (Gen.elements [ true; false ]) |> Gen.map Launch.House
          path |> Gen.map Launch.Review ]
    |> Arb.fromGen


holds
    200
    "a launch written out and read back is the same launch"
    (Prop.forAll launches (fun launch -> Launch.read playing (Launch.words launch) = Ok launch))

report
    "a line still carrying the runner in front of it is read all the same"
    (Ok(Launch.Join("greg-pc", Some "a1b2c3", None, None)))
    (Launch.read playing [ "dotnet"; "run"; "--"; "join"; "greg-pc"; "--token"; "a1b2c3" ])

report
    "a console can say which table of a house it means"
    (Ok(Launch.Join("greg-pc", None, None, Some "kbd4-9mtx-7rfp")))
    (Launch.read playing [ "join"; "greg-pc"; "--table"; "kbd4-9mtx-7rfp" ])

report
    "a line that says nothing to open is refused, saying what there is to open"
    true
    (match Launch.read playing [] with
     | Error problem -> problem.Contains "does not say what to open" && problem.Contains "replay"
     | Ok _ -> false)

report
    "and one that is all options and no command is refused where the first of them is"
    true
    (match Launch.read playing [ "--seed"; "42" ] with
     | Error problem -> problem.Contains "seed"
     | Ok _ -> false)

report
    "an option said twice is refused rather than the second quietly winning"
    true
    (match Launch.read playing [ "play"; "2"; "--seed"; "1"; "--seed"; "2" ] with
     | Error problem -> problem.Contains "seed"
     | Ok _ -> false)

report
    "and so are two counts of players"
    true
    (match Launch.read playing [ "play"; "2"; "3" ] with
     | Error _ -> true
     | Ok _ -> false)

report
    "only a leading 'dotnet run --' is taken off a pasted line, so a word at a door may be 'run'"
    (Ok(Launch.Join("greg-pc", None, Some "run", None)))
    (Launch.read playing [ "join"; "greg-pc"; "--code"; "run" ])

report
    "a machine asked for by a name the game does not offer is refused, naming the ones it does"
    true
    (match Launch.read playing [ "play"; "2"; "--rival"; "cunning" ] with
     | Error problem -> problem.Contains "easy, medium, hard" && not (problem.Contains "you")
     | Ok _ -> false)

report
    "and at a game with no machine at all, the refusal says so"
    (Error "This game has no machine to play it.")
    (Launch.read { playing with Skills = [] } [ "play"; "2"; "--rival"; "hard" ])

report
    "'vs' at the menu lists the machines, not every kind of sitter"
    true
    (match Menu.choose playing standard "vs cunning" with
     | Error problem -> problem.Contains "easy, medium, hard" && not (problem.Contains "joins")
     | Ok _ -> false)

report
    "and more machines than the table seats are refused in the count's own words"
    (Error "6 players? The game takes 2 to 5.")
    (Menu.choose playing standard "vs hard hard hard hard hard" |> Result.map ignore)

report
    "and at a game with no machine, 'vs' says so"
    (Error "This game has no machine to play it.")
    (Menu.choose { playing with Skills = [] } standard "vs hard" |> Result.map ignore)

report
    "a lone word the menu does not know is said not to be known, rather than called a number"
    true
    (match Menu.choose playing standard "setings" with
     | Error problem -> problem.StartsWith "I don't know how to 'setings'"
     | Ok _ -> false)


let private through (words: string list) =
    let mutable opened = None
    let said = new IO.StringWriter()
    let out, err = Console.Out, Console.Error

    let code =
        try
            Console.SetOut said
            Console.SetError said

            Launch.run
                playing
                (fun _ launch ->
                    opened <- Some launch
                    0)
                words
        finally
            Console.SetOut out
            Console.SetError err

    code, opened

holds
    200
    "the command line accepts every line the program can write, and reads it the same way"
    (Prop.forAll launches (fun launch ->
        match through (Launch.words launch) with
        | 0, Some opened -> opened = launch
        | _ -> false))


let private turnedAway words =
    let code, opened = through words
    code <> 0 && opened = None

report "a table of nine is turned away at the door" true (turnedAway [ "play"; "9" ])

report "so is a view nobody has" true (turnedAway [ "play"; "2"; "--view"; "fancy" ])

report "so is a colour nobody has" true (turnedAway [ "play"; "2"; "--colour"; "blue=beige" ])

report "so is a colour for something nobody draws" true (turnedAway [ "play"; "2"; "--colour"; "walls=teal" ])

report "so is a colour said the wrong way round" true (turnedAway [ "play"; "2"; "--colour"; "teal" ])

report "and a command nobody has" true (turnedAway [ "frobnicate" ])


report "an option nobody has is turned away too" true (turnedAway [ "play"; "2"; "--vew"; "rich" ])

report "including one that is nearly the word at a door" true (turnedAway [ "host"; "3"; "--cod"; "sesame" ])


report "an address that is not one is refused before a table is opened" true (turnedAway [ "host"; "3"; "--at"; "my table" ])


report "a way of playing nobody has is turned away" true (turnedAway [ "play"; "2"; "--rival"; "cunning" ])

report
    "and so are more machines than there are seats for them"
    true
    (turnedAway [ "play"; "2"; "--rival"; "easy"; "--rival"; "hard" ])

report "which `serve` says too, dealing the same table" true (turnedAway [ "serve"; "2"; "--rival"; "easy"; "--rival"; "hard" ])


let private saved = "logs/2026-08-02-215823-2p-seed42.log"

report "a count said alongside a record is refused" true (turnedAway [ "play"; "2"; "--from"; saved ])

report "and a seed" true (turnedAway [ "play"; "--from"; saved; "--seed"; "42" ])

report "and a machine" true (turnedAway [ "serve"; "--from"; saved; "--rival"; "hard" ])

report
    "and the refusal says which of the two to drop"
    true
    (match Launch.read playing [ "play"; "2"; "--from"; saved ] with
     | Error problem -> problem.Contains "--from" && problem.Contains "how many are playing"
     | Ok _ -> false)


report
    "a game asked for with no number is dealt for the fewest that can play"
    (0, Some(Launch.Play(Start.Dealt(Table.MinPlayers, None, []))))
    (through [ "play" ])

report
    "a seed left unsaid is left unsaid, for the clock to answer"
    (0, Some(Launch.Play(Start.Dealt(3, None, []))))
    (through [ "play"; "3" ])

report
    "and a seed given is carried through"
    (0, Some(Launch.Play(Start.Dealt(3, Some 42UL, []))))
    (through [ "play"; "3"; "--seed"; "42" ])

report
    "how the board is drawn can be said in either spelling"
    (0, Some(Launch.Play(Start.Dealt(2, None, []))))
    (through [ "play"; "2"; "--colour"; "blue=teal" ])

report
    "a game with nobody said to play it is a game between people"
    (0, Some(Launch.Play(Start.Dealt(3, None, []))))
    (through [ "play"; "3" ])

report
    "and the machines are taken in the order they were named"
    (0, Some(Launch.Play(Start.Dealt(3, None, [ "hard"; "easy" ]))))
    (through [ "play"; "3"; "--rival"; "hard"; "--rival"; "easy" ])


let private without launch =
    match launch with
    | Launch.Serve(start, reach) -> Launch.Serve(start, { reach with Doorway = Ajar })
    | Launch.Host(start, reach) -> Launch.Host(start, { reach with Doorway = Ajar })
    | opened -> opened

let private unlocked words =
    let code, opened = through words
    code, opened |> Option.map without

report
    "a browser's table takes them the same way"
    (0, Some(Launch.Serve(Start.Dealt(2, Some 42UL, [ "medium" ]), Reach.ajar)))
    (unlocked [ "serve"; "2"; "--seed"; "42"; "-r"; "medium" ])


report
    "a saved game can be taken up at this keyboard"
    (0, Some(Launch.Play(Start.Saved saved)))
    (through [ "play"; "--from"; saved ])

report "or in a browser" (0, Some(Launch.Serve(Start.Saved saved, Reach.ajar))) (unlocked [ "serve"; "--from"; saved; "--open" ])

report
    "or as a table others join"
    (0, Some(Launch.Host(Start.Saved saved, Reach.ajar)))
    (unlocked [ "host"; "--from"; saved; "--open" ])


report
    "and 'replay' is the short way of saying the same thing"
    (through [ "play"; "--from"; saved ])
    (through [ "replay"; saved ])

report "a saved game can be reviewed instead" (0, Some(Launch.Review saved)) (through [ "review"; saved ])

report
    "drawn whichever way it is asked for"
    (0, Some(Launch.Review saved))
    (through [ "review"; saved; "--view"; "plain"; "--colour"; "blue=teal" ])

report "and a review of nothing in particular is turned away" true (turnedAway [ "review" ])

report
    "the program's help offers it beside 'replay'"
    true
    (match Launch.taken playing [ "--help" ] with
     | Printed text ->
         text.Contains "review logs/<saved>.log"
         && text.Contains "walk through a saved game"
     | _ -> false)


let private door words =
    match through words with
    | 0, Some(Launch.Host(_, reach)) -> Ok reach.Doorway
    | 0, Some(Launch.Serve(_, reach)) -> Ok reach.Doorway
    | code, _ -> Error code

report
    "a table opened with nothing said about its door gets a word for it"
    true
    (match door [ "host"; "3" ] with
     | Ok(Locked code) -> code.Length >= 12
     | Ok Ajar
     | Error _ -> false)

report
    "and so does a game served to a browser"
    true
    (match door [ "serve"; "2" ] with
     | Ok(Locked _) -> true
     | _ -> false)

report "a word given is the word used" (Ok(Locked "open sesame")) (door [ "host"; "3"; "--code"; "open sesame" ])

report "and a table said to be open has no word at all" (Ok Ajar) (door [ "host"; "3"; "--open" ])

report "the same word twice running is the same word" (door [ "host"; "3" ]) (door [ "serve"; "2" ])


report "a table cannot be both open and locked" true (turnedAway [ "host"; "3"; "--open"; "--code"; "sesame" ])

report "nor be its own word for nothing" true (turnedAway [ "host"; "3"; "--code"; "  " ])

report "a certificate nobody has is refused before anything is dealt" true (turnedAway [ "host"; "3"; "--cert"; "nowhere.pfx" ])

report
    "and https cannot both end here and end in front of this"
    true
    (turnedAway [ "host"; "3"; "--cert"; certificate; "--behind" ])

report
    "a password with no certificate to unlock says so"
    true
    (turnedAway [ "host"; "3"; "--behind"; "--cert-password"; "hunter two" ])

report "and a port nobody has is not a port" true (turnedAway [ "host"; "3"; "--port"; "70000" ])

report
    "a table behind something that holds the certificate speaks https all the same"
    (0,
     Some(
         Launch.Host(
             Start.Dealt(3, None, []),
             { Reach.ajar with
                 Wrapping = Ahead
                 Address = Some "stones.example.org" }
         )
     ))
    (unlocked [ "host"; "3"; "--behind"; "--at"; "stones.example.org"; "--open" ])


let private chosen line = Menu.choose playing standard line

let private settings palette =
    let drawn =
        Playable.offered AtATerminal palette playing |> List.map (fun view -> view.Name)

    Options.video drawn (List.head drawn) palette

let private dealing choice =
    match choice with
    | Ok(Menu.Deal(sitters, seed)) -> Ok("deal", Seating.line sitters, seed)
    | Ok(Menu.Serve(sitters, seed, _)) -> Ok("serve", Seating.line sitters, seed)
    | Ok(Menu.Host(sitters, seed, _)) -> Ok("host", Seating.line sitters, seed)
    | Ok(Menu.Sitting(sitters, _)) -> Ok("seats", Seating.line sitters, None)
    | Ok _ -> Error "that is not a game to deal"
    | Error problem -> Error problem

let private reaching choice =
    match choice with
    | Ok(Menu.Serve(_, _, reach))
    | Ok(Menu.Host(_, _, reach))
    | Ok(Menu.Sitting(_, reach)) -> Ok(reach |> Option.map Reach.line)
    | Ok(Menu.Reaching(_, reach)) -> Ok(Some(Reach.line reach))
    | Ok _ -> Error "that is not a table to open"
    | Error problem -> Error problem

report
    "'vs' deals a seat for you and one for each machine named"
    (Ok("deal", "you easy hard", None))
    (dealing (chosen "vs easy hard"))

report "and the browser's table is asked for the same way" (Ok("serve", "you medium", None)) (dealing (chosen "serve vs medium"))

report
    "'vs' with nobody named says what to name"
    true
    (match chosen "vs" with
     | Error problem -> problem.Contains "easy, medium, hard"
     | Ok _ -> false)

report
    "and a table it would deal too big is refused, rather than dealt"
    true
    (match chosen "vs easy easy hard hard medium" with
     | Error problem ->
         problem.Contains "6"
         && problem.Contains $"The game takes {Table.MinPlayers} to {Table.MaxPlayers}"
     | Ok _ -> false)

report
    "a way of playing nobody has is refused here too"
    true
    (match chosen "vs cunning" with
     | Error problem -> problem.Contains "not a way for the machine to play"
     | Ok _ -> false)


report "a bare number is still a table of people" (Ok("deal", "you you you you", None)) (dealing (chosen "4"))

report "and it still takes a seed after it" (Ok("deal", "you you", Some 42UL)) (dealing (chosen "2 42"))

report "a seat may be named outright, one word each" (Ok("deal", "you hard you", None)) (dealing (chosen "play you hard you"))

report "and the machine may have the first of them" (Ok("deal", "medium you", None)) (dealing (chosen "play medium you"))

report
    "anybody joining makes it a table to open rather than a game to deal"
    (Ok("host", "you hard joins", None))
    (dealing (chosen "play you hard joins"))

report "which is all 'host' ever meant, said shorter" (Ok("host", "joins joins joins", None)) (dealing (chosen "host 3"))

report "and 'vs' is the long way round too" (dealing (chosen "play you medium")) (dealing (chosen "vs medium"))

report
    "a seating the table would refuse is refused where it is named"
    true
    (match chosen "play you" with
     | Error problem ->
         problem.Contains "1 player?"
         && problem.Contains $"The game takes {Table.MinPlayers} to {Table.MaxPlayers}"
     | Ok _ -> false)

report
    "and a word nobody has is refused there too, saying what there is"
    true
    (match chosen "play you sneaky you" with
     | Error problem -> problem.Contains "is not somebody to seat"
     | Ok _ -> false)


report
    "a browser's game cannot have anybody joining it"
    true
    (match chosen "serve you joins" with
     | Error problem -> problem.Contains "one hot seat"
     | Ok _ -> false)

report
    "and the menu says the machine is on offer"
    true
    ((Keys.draw 100 None (Menu.screen playing plain false)).Contains "vs <skill>...")


report
    "a table joined from the menu carries the word at its door"
    true
    (match chosen "join stones.example.org kbd4-9mtx-7rfp" with
     | Ok(Menu.Join(address, Some code)) -> address = "stones.example.org" && code = "kbd4-9mtx-7rfp"
     | _ -> false)

report
    "and one with no word said says none"
    true
    (match chosen "join greg-pc" with
     | Ok(Menu.Join(_, None)) -> true
     | _ -> false)


let private front = Menu.screen playing plain false

let rec private everyRow (screen: Keys.Screen) =
    screen.Rows
    |> List.collect (fun row ->
        row
        :: (match row.Pick with
            | Keys.Opens under -> everyRow under
            | _ -> []))

let rec private everyScreen (screen: Keys.Screen) =
    screen
    :: (screen.Rows
        |> List.collect (fun row ->
            match row.Pick with
            | Keys.Opens under -> everyScreen under
            | _ -> []))

let private linesOf (row: Keys.Row) =
    (match row.Pick with
     | Keys.Sends line -> [ line ]
     | Keys.Types text -> [ text + "5000" ]
     | Keys.Opens _ -> [])
    @ (match row.Turns with
       | Some turn -> [ turn -1; turn 1 ]
       | None -> [])

let private unread reader screen =
    everyRow screen
    |> List.collect linesOf
    |> List.filter (fun line ->
        match reader line with
        | Ok _ -> false
        | Error _ -> true)

report "every row the menu offers stands for a line the menu itself can read" [] (unread chosen front)

let private record: Transcript.Saved =
    { Path = saved
      Named = saved
      Game = Some "turncoats"
      Players = 2
      Seed = 42UL
      Moves = 12
      Written = DateTime(2026, 8, 2, 21, 58, 23) }

report
    "a saved game on the list opens on taking it up and reviewing it, and nothing else"
    [ $"taken up: {saved}"; $"reviewed: {saved}" ]
    (match (Menu.continuing playing [ record ]).Rows with
     | [ { Pick = Keys.Opens choosing } ] ->
         choosing.Rows
         |> List.collect linesOf
         |> List.map (fun line ->
             match chosen line with
             | Ok(Menu.Replay path) -> $"taken up: {path}"
             | Ok(Menu.Review path) -> $"reviewed: {path}"
             | Ok _ -> $"'{line}' is something else"
             | Error problem -> problem)
     | _ -> [ "the record is not one row that opens" ])

report "and every row on that list stands for a line the menu can read" [] (unread chosen (Menu.continuing playing [ record ]))

report
    "'review' at the menu names a record outright, as 'replay' does"
    (true, true)
    ((match chosen $"review {saved}" with
      | Ok(Menu.Review path) -> path = saved
      | _ -> false),
     (match chosen "review" with
      | Error problem -> problem.Contains "review <file>"
      | Ok _ -> false))

report
    "and the same on the colour screen, where turning walks a slot through the colours"
    []
    (unread (Options.chooseVideo standard) (settings standard))


let private everySeating =
    let rec grown seats =
        if seats = 0 then
            [ [] ]
        else
            grown (seats - 1)
            |> List.collect (fun rest -> Seating.all playing.Skills |> List.map (fun sitter -> sitter :: rest))

    [ Table.MinPlayers .. Table.MaxPlayers ] |> List.collect grown

let private everyReach =
    [ Reach.ajar
      Reach.locked "kbd4-9mtx-7rfp"
      { Reach.locked "kbd4-9mtx-7rfp" with
          Port = 8443
          Wrapping = Ahead
          Address = Some "stones.example.org" }
      { Reach.ajar with
          Wrapping = Kept("stones.pfx", None) } ]

report
    "and every row on every seat list there could be stands for a line the menu can read"
    []
    (everySeating
     |> List.collect (fun sitters ->
         everyReach
         |> List.collect (fun reach -> unread chosen (Menu.seats playing sitters reach))))

report
    "and so does every row on the screen behind it, whatever it is holding"
    []
    (everySeating
     |> List.truncate 40
     |> List.collect (fun sitters ->
         everyReach
         |> List.collect (fun reach -> unread chosen (Menu.reaches "kbd4-9mtx-7rfp" sitters reach))))

report
    "a front door with a list of games behind it can be walked back out of"
    true
    (front.Backs = None && (Menu.screen playing plain true).Backs = Some "back")

report
    "and that way out is a line the menu reads as going back"
    true
    (match (Menu.screen playing plain true).Backs with
     | Some line ->
         match chosen line with
         | Ok Menu.Backing -> true
         | _ -> false
     | None -> false)

report
    "the way back out of the seat list is a line too, and it goes back rather than dealing"
    true
    (match (Menu.seats playing (Seating.here 2) Reach.ajar).Backs with
     | Some line ->
         match chosen line with
         | Ok Menu.Backing -> true
         | _ -> false
     | None -> false)

report
    "and the way back out of the one behind it lands at the seats, holding what was settled"
    (Ok(Some "port:8443 open behind at:stones.example.org"))
    (match
        (Menu.reaches
            "kbd4-9mtx-7rfp"
            (Seating.hosting 2)
            { Reach.ajar with
                Port = 8443
                Wrapping = Ahead
                Address = Some "stones.example.org" })
            .Backs
     with
     | Some line -> reaching (chosen line)
     | None -> Error "there was no way back")

report
    "the way back out of a screen is a line too"
    true
    (match (settings standard).Backs with
     | Some line ->
         match Options.chooseVideo standard line with
         | Ok Options.Done -> true
         | _ -> false
     | None -> false)


let private waysOffered =
    [ "compile", "Draft three protocols and play across the table."
      "compile-control", "The same, with the optional rule." ]

report
    "every row on the settings menu stands for a line the menu itself reads"
    []
    (unread Options.choose (Options.screen (List.length waysOffered)))

report
    "and every row on the Audio page, including the one that turns over"
    []
    (unread Options.chooseAudio (Options.audio true)
     @ unread Options.chooseAudio (Options.audio false))

report
    "and every row on the Game page, whichever way is in play"
    []
    (waysOffered
     |> List.collect (fun (name, _) -> unread (Options.chooseGame waysOffered) (Options.game waysOffered name)))

report
    "a game with one way to play it still draws a page that reads"
    []
    (unread (Options.chooseGame [ List.head waysOffered ]) (Options.game [ List.head waysOffered ] "compile"))

report
    "the way back out of each page is a line that page reads as going back"
    [ true; true; true; true; true ]
    ([ Options.screen 2, Options.choose
       Options.audio true, Options.chooseAudio
       Options.game waysOffered "compile", Options.chooseGame waysOffered
       settings standard, Options.chooseVideo standard
       Options.keyboard Keymap.standard, Options.chooseKeyboard Keymap.standard ]
     |> List.map (fun ((screen: Keys.Screen), reader) ->
         match screen.Backs with
         | Some line ->
             match reader line with
             | Ok Options.Done -> true
             | _ -> false
         | None -> false))

report
    "'save' is a line every page reads as keeping the lot"
    [ true; true; true; true ]
    ([ Options.chooseAudio
       Options.chooseGame waysOffered
       Options.chooseVideo standard
       Options.chooseKeyboard Keymap.standard ]
     |> List.map (fun reader ->
         match reader "save" with
         | Ok Options.Keep -> true
         | _ -> false))

report
    "the settings menu opens the keys page by name"
    true
    (match Options.choose "keys" with
     | Ok(Options.Opening Options.Keyboard) -> true
     | _ -> false)

let private rebound keymap line =
    match Options.chooseKeyboard keymap line with
    | Ok(Options.Rebound keymap) -> Ok(Keymap.lines keymap)
    | Ok _ -> Error "that was not a key moved"
    | Error problem -> Error problem

report
    "every row on the keys page turns its key to a letter the page reads, both ways"
    []
    (everyRow (Options.keyboard Keymap.standard)
     |> List.collect (fun row ->
         match row.Turns with
         | Some turn -> [ turn -1; turn 1 ]
         | None -> [])
     |> List.filter (fun line -> rebound Keymap.standard line |> Result.isError))

report
    "and taking one writes the start of the line, for the letter to finish"
    (Ok
        [ "key up j"
          "key down s"
          "key left a"
          "key right d"
          "key previous q"
          "key next e"
          "key seal r"
          "key above i"
          "key below k"
          "key unit f" ])
    (match (List.head (Options.keyboard Keymap.standard).Rows).Pick with
     | Keys.Types text -> rebound Keymap.standard (text + "j")
     | _ -> Error "the row does not wait for a letter")

report
    "a letter another key already has is refused, in words that say which"
    (Error "'s' cannot both move up and move down. Give one of them another letter.")
    (rebound Keymap.standard "key up s")

report
    "and a key the page does not know is refused, naming the ones it does"
    (Error "'sideways' is not a key that can be moved. There is up, down, left, right, previous, next, seal, above, below, unit.")
    (rebound Keymap.standard "key sideways x")

report
    "reset puts every letter back"
    (Ok(Keymap.lines Keymap.standard))
    (match Keymap.bound [ (Up, "j"); (Seal, "x") ] with
     | Ok moved -> rebound moved "reset"
     | Error problem -> Error problem)


let private saidBack settings =
    Settings.write settings |> Settings.read |> fst

report
    "a bell turned off is written down and read back off"
    (false, true)
    (Settings.none |> Settings.ringing false |> saidBack |> Settings.bell,
     Settings.none |> Settings.ringing true |> saidBack |> Settings.bell)

report
    "and nobody having said anything about it rings, which is what every table did before there was a way to say"
    true
    (Settings.bell Settings.none)

report
    "a way of playing is written down under the game that offers it, and read back"
    (Some "compile-control")
    (Settings.none
     |> Settings.playing "compile" "compile-control"
     |> saidBack
     |> Settings.plays "compile")

report
    "keeping this game's colours does not forget which way it is being played"
    (Some "compile-control", Some "plain")
    (let kept =
        Settings.none
        |> Settings.playing "compile" "compile-control"
        |> Settings.keeping "compile" "plain" standard
        |> saidBack

     Settings.plays "compile" kept, Settings.drawn "compile" kept)

report
    "a way of playing said above the games is complained about rather than swallowed"
    true
    (Settings.read "plays compile-control" |> snd |> List.isEmpty |> not)

report
    "and a bell said under one game is too, being nobody's game in particular"
    true
    (Settings.read "[compile]\nbell on" |> snd |> List.isEmpty |> not)

report
    "a bell that is neither on nor off is a complaint and not a silence"
    true
    (Settings.read "bell sometimes" |> snd |> List.isEmpty |> not)

report
    "a settings file written by another program can open with a byte order mark, and is read all the same"
    (Some "rich", [])
    (let settings, problems = Settings.read "\uFEFFview rich\n"
     Settings.drawn "compile" settings, problems)

report
    "a file with nothing in it settles nothing, and complains of nothing"
    (None, true, [])
    (let settings, problems = Settings.read ""
     Settings.drawn "compile" settings, Settings.bell settings, problems)

report
    "a game's name left unclosed is complained about, and told how to close it"
    true
    (match Settings.read "[compile\nview rich" |> snd with
     | [ problem ] -> problem.Contains "does not close" && problem.Contains "'[compile]'"
     | _ -> false)

report
    "a colour said above any game is complained about, since it does not say whose"
    true
    (match Settings.read "blue teal" |> snd with
     | [ problem ] -> problem.Contains "nothing above it says which game"
     | _ -> false)

report
    "and a line that is none of the five is complained about, saying what the five are"
    true
    (match Settings.read "frobnicate" |> snd with
     | [ problem ] ->
         problem.Contains
             "'frobnicate' is not 'view <name>', 'bell on', 'key <what> <letter>', 'plays <name>' or '<what> <colour>'"
     | _ -> false)

let private swapped =
    Keymap.bound [ (Up, "s"); (Down, "w"); (Seal, "x") ]
    |> Result.defaultWith (fun problem -> failwith problem)

report
    "the letters are written as one line a key, and read back as they were"
    (Keymap.lines swapped, Keymap.lines swapped)
    (let kept = Settings.none |> Settings.keying swapped

     let written =
         (Settings.write kept).Split '\n'
         |> Array.map (fun line -> line.Trim())
         |> Array.filter (fun line -> line.StartsWith "key ")
         |> List.ofArray

     written, kept |> saidBack |> Settings.keymap |> Keymap.lines)

report
    "a file that says nothing about the keys keeps the usual ones"
    (Keymap.lines Keymap.standard)
    (Settings.read "bell on" |> fst |> Settings.keymap |> Keymap.lines)

report
    "a swap written by hand reads the same whichever line comes first"
    ([ "key up s"; "key down w" ], [])
    (let settings, problems = Settings.read "key down w\nkey up s"
     Keymap.lines (Settings.keymap settings) |> List.truncate 2, problems)

report
    "a key said under one game is complained about, being nobody's game in particular"
    true
    (match Settings.read "[compile]\nkey up j" |> snd with
     | [ problem ] -> problem.Contains "said about every game at once"
     | _ -> false)

report
    "and a letter on two keys is one complaint, and the usual letters rather than half of them"
    (Keymap.lines Keymap.standard, 1)
    (let settings, problems = Settings.read "key up j\nkey down j"
     Keymap.lines (Settings.keymap settings), List.length problems)

report
    "a key with a name nobody has is complained about, naming the ones there are"
    true
    (match Settings.read "key sideways x" |> snd with
     | [ problem ] -> problem.Contains "There is up, down, left, right, previous, next, seal, above, below, unit."
     | _ -> false)


let private colourNames (shades: Shade list) =
    shades |> List.map (fun shade -> shade.Name)

report
    "a colours file adds a colour by name and six hex digits"
    (true, [])
    (let shades, problems = Palette.fromText "rust #b7410e"
     List.contains "rust" (colourNames shades), problems)

report
    "'no <name>' drops one, and dropping one there is none of is complained about"
    (false, true)
    (List.contains "crimson" (colourNames (fst (Palette.fromText "no crimson"))),
     snd (Palette.fromText "no beige")
     |> List.exists (fun said -> said.Contains "'no beige' drops a colour there is none of"))

report
    "a name is letters only"
    true
    (snd (Palette.fromText "rust2 #b7410e")
     |> List.exists (fun said -> said.Contains "Letters only"))

report
    "and a colour is six hex digits"
    true
    (snd (Palette.fromText "rust b741")
     |> List.exists (fun said -> said.Contains "six hex digits"))

report
    "a file that drops every colour leaves the usual ones standing, and says so"
    (colourNames Palette.catalogue, true)
    (let shades, problems =
        Palette.catalogue
        |> List.map (fun shade -> $"no {shade.Name}")
        |> String.concat "\n"
        |> Palette.fromText

     colourNames shades, problems |> List.exists (fun said -> said.Contains "leaves no colours at all"))

report
    "and one that opens with a byte order mark is read as if it did not"
    (true, [])
    (let shades, problems = Palette.fromText "\uFEFFrust #b7410e"
     List.contains "rust" (colourNames shades), problems)

report
    "and no two rows on one screen answer to the same number"
    []
    (everyScreen front @ [ Options.keyboard Keymap.standard ]
     |> List.collect (fun screen -> screen.Rows |> List.choose (fun row -> row.Digit) |> List.countBy id)
     |> List.filter (fun (_, many) -> many > 1))


let private key press =
    ConsoleKeyInfo('\000', press, false, false, false)

let private letter (typed: char) =
    ConsoleKeyInfo(typed, enum<ConsoleKey> 0, false, false, false)

let private spelt (text: string) = text |> Seq.map letter |> List.ofSeq

let private walkingWith keymap (board: Keys.Steered) at keys =
    let rec next standing keys =
        match keys with
        | [] -> None
        | key :: rest ->
            match Keys.answer keymap key standing with
            | Keys.Steering standing
            | Keys.Scrolling(standing, _) -> next standing rest
            | Keys.Answered(line, _) -> Some line

    next (Keys.standing board at) keys

let private walkingAt at screen keys =
    walkingWith Keymap.standard (Keys.steered screen) at keys

let private walking screen keys = walkingAt [] screen keys

let private walked keys = walking front keys

report "the number of a row picks it outright" (Some "settings") (walked [ letter '5' ])

report
    "and a number on the list it opens is the answer to what that list asked"
    (Some "seats you you you")
    (walked [ letter '1'; letter '3' ])

report
    "which is the same line typing it would have sent"
    (Ok("seats", "you you you", None))
    (dealing (chosen "seats you you you"))

report "up from the top of the list is the bottom of it" (Some "quit") (walked [ letter 'w'; key ConsoleKey.Enter ])

report
    "the arrows and Tab move nothing, since only the letters steer"
    (Some "quit")
    (walked
        [ key ConsoleKey.DownArrow
          key ConsoleKey.Tab
          key ConsoleKey.DownArrow
          key ConsoleKey.RightArrow
          key ConsoleKey.UpArrow
          letter 'w'
          key ConsoleKey.Enter ])

report
    "and a letter that steers nothing does nothing, rather than starting a line"
    (Some "settings")
    (walked [ letter 'j'; letter 'x'; letter '5' ])

report
    "the space bar opens the prompt, so a line that begins with a steering letter can be said"
    (Some "search")
    (walked ([ key ConsoleKey.Spacebar ] @ spelt "search" @ [ key ConsoleKey.Enter ]))

let private remapped =
    Keymap.rebind Up "j" Keymap.standard
    |> Result.defaultWith (fun problem -> failwith problem)

report
    "with up moved to j, j moves up and w does nothing at all"
    (Some "quit")
    (walkingWith remapped (Keys.steered front) [] [ letter 'w'; letter 'j'; key ConsoleKey.Enter ])

report
    "a row that needs more writes the part it knows and waits for the rest"
    (Some "join elsewhere")
    (walked (
        [ letter '2' ]
        @ ([ 'e'; 'l'; 's'; 'e'; 'w'; 'h'; 'e'; 'r'; 'e' ] |> List.map letter)
        @ [ key ConsoleKey.Enter ]
    ))


report
    "and once a line is underway every steering letter is a letter, the page and the seal included"
    (Some "wade request")
    (walked ([ key ConsoleKey.Spacebar ] @ spelt "wade request" @ [ key ConsoleKey.Enter ]))

// The prompt is a mode, and this is why it had to become one. Reading "is somebody typing" off
// "has anything been typed yet" left every line beginning with w, a, s or d impossible to say: the
// first press steered instead of starting the line, so there was never a line under way for the
// rest of it to belong to. The space bar hands the keyboard over, and then the four are letters.
report
    "a line may begin with one of the steering letters, once the prompt is open"
    (Some "settings")
    (walked (
        [ key ConsoleKey.Spacebar ]
        @ ([ 's'; 'e'; 't'; 't'; 'i'; 'n'; 'g'; 's' ] |> List.map letter)
        @ [ key ConsoleKey.Enter ]
    ))

report
    "and the space that opened it is not one of the letters"
    (Some "rules")
    (walked (
        [ key ConsoleKey.Spacebar ]
        @ ([ 'r'; 'u'; 'l'; 'e'; 's' ] |> List.map letter)
        @ [ key ConsoleKey.Enter ]
    ))

report
    "with the prompt shut those same letters still steer"
    (Some "rules")
    (walked (List.replicate 5 (letter 's') @ [ key ConsoleKey.Enter ]))

report
    "escape leaves the prompt rather than the screen, and what was half-typed goes with it"
    (Some "quit")
    (walked (
        [ key ConsoleKey.Spacebar ]
        @ ([ 's'; 'a'; 'v' ] |> List.map letter)
        @ [ key ConsoleKey.Escape; letter '7' ]
    ))

report
    "and rubbing a line back to nothing leaves the prompt as well"
    (Some "quit")
    (walked
        [ key ConsoleKey.Spacebar
          letter 'x'
          key ConsoleKey.Backspace
          key ConsoleKey.Backspace
          letter '7' ])

report
    "a row that writes the beginning of a line hands the keyboard over with it"
    (Some "join wsad")
    (walked (
        [ letter '2' ]
        @ ([ 'w'; 's'; 'a'; 'd' ] |> List.map letter)
        @ [ key ConsoleKey.Enter ]
    ))

// A board is as long as it likes and a window is not. Clearing the terminal and then writing more
// lines than it holds is what made a tall screen arrive in pieces - the terminal scrolled what had
// just been cleared, and the eye caught the halves. What must never be cut is the way off the
// screen: the rows, the note and the prompt.
let private plainly (text: string) = text

report
    "a board taller than the window is cut to what is left after the rows and the prompt"
    ([ for at in 1..15 -> $"board {at}" ])
    (Screens.fitting 24 8 plainly 0 [ for at in 1..40 -> $"board {at}" ]
     |> List.truncate 15)

report
    "and what is drawn fits in the room there is"
    16
    (Screens.fitting 24 8 plainly 0 [ for at in 1..40 -> $"board {at}" ]
     |> List.length)

report
    "and what was cut says so"
    true
    (Screens.fitting 24 8 plainly 0 [ for at in 1..40 -> $"board {at}" ]
     |> List.last
     |> fun said -> said.Contains "more lines" && said.Contains "25")

report "and the whole of it is drawn where it fits" [ "one"; "two" ] (Screens.fitting 24 8 plainly 0 [ "one"; "two" ])

report
    "and nothing is cut where there is no window to cut it to"
    40
    (Screens.fitting System.Int32.MaxValue 8 plainly 0 [ for at in 1..40 -> $"board {at}" ]
     |> List.length)

report
    "and a window with no room left at all is left alone rather than cut to nothing"
    40
    (Screens.fitting 9 8 plainly 0 [ for at in 1..40 -> $"board {at}" ]
     |> List.length)

// Scrolled, a board says it was cut at its head as well as its foot. Twenty-four lines with eight of
// them the list leaves sixteen for the board, and its foot is in sight twenty-five lines down.
let private tall = [ for at in 1..40 -> $"board {at}" ]

report
    "a board scrolled down has that many lines gone from its head, and says so there"
    ([ "  ... 12 lines above" ] @ [ for at in 13..26 -> $"board {at}" ])
    (Screens.fitting 24 8 plainly 12 tall |> List.truncate 15)

report
    "and still fits in the room there is, saying what is below as well"
    (16, true)
    (Screens.fitting 24 8 plainly 12 tall
     |> fun drawn -> List.length drawn, (List.last drawn).Contains "14 more lines")

report "and one line gone is one line" "  ... 1 line above" (Screens.fitting 24 8 plainly 1 tall |> List.head)

report
    "and scrolling past the foot stops at it, with nothing said below"
    ([ "  ... 25 lines above" ] @ [ for at in 26..40 -> $"board {at}" ])
    (Screens.fitting 24 8 plainly 1000 tall)

report "and a board that fits is not scrolled at all" [ "one"; "two" ] (Screens.fitting 24 8 plainly 5 [ "one"; "two" ])

// A list is cut the same way when it is too tall for the window by itself, and then what decides how
// far down it is drawn is the mark: a marked row out of sight is a list somebody walks blind.
let private long: Keys.Screen =
    { Title = "Long"
      Prose = [ for at in 1..6 -> $"prose {at}" ]
      Rows = [ for at in 0..19 -> Keys.sends (Keys.nth at) $"thing {at}" "what it is" "one" ]
      Note = [ "note 1"; "note 2" ]
      Backs = None }

/// The list as it is drawn in a window with `room` lines left for it, the row at `at` marked.
let private walkedTo room at =
    let lines, marked = Keys.laid 80 (Some at) long
    Screens.fitting room 0 plainly (Screens.following room 0 (List.length lines) marked.Value) lines

let private showsRow at drawn =
    drawn
    |> List.exists (fun (line: string) -> line.Contains "->" && line.Contains $"thing {at} ")

report
    "a list taller than the window opens at its head, which is as far up as the marked row allows"
    ("=== Long ===", "  ... 23 more lines below", 12)
    (let drawn = walkedTo 12 0 in drawn[1], List.last drawn, List.length drawn)

report
    "and wherever the mark is walked its row is in sight, in a window of any height"
    []
    [ for room in 3..40 do
          for at in 0..19 do
              if not (walkedTo room at |> showsRow at) then yield room, at ]

report
    "and never draws more than there is room for"
    []
    [ for room in 3..40 do
          for at in 0..19 do
              if List.length (walkedTo room at) > room then yield room, at ]

report
    "and has the two rows after it in sight as well"
    true
    (walkedTo 12 10 |> List.exists (fun line -> line.Contains "thing 12"))

report
    "and at the last row shows the note under it"
    (true, "  note 2")
    (let drawn = walkedTo 12 19

     showsRow 19 drawn, drawn |> List.filter (fun line -> line <> "") |> List.last)

report
    "the marked row of a list in columns is the line it is drawn on"
    [ for at in 0..11 -> true ]
    (let screen =
        { long with
            Rows = [ for at in 0..11 -> Keys.sends None $"thing {at} " "" "one" ] }

     [ for at in 0..11 do
           let lines, marked = Keys.laid 80 (Some at) screen
           yield lines[fst marked.Value].Contains "->" ])

report "and a list with nothing marked has no line to keep in sight" None (Keys.laid 80 None long |> snd)

report
    "backing out of a list opened by mistake comes back to the one it was opened from"
    (Some "quit")
    (walked [ letter '1'; key ConsoleKey.Escape; letter '7' ])

report
    "and backing out of the front door does nothing, there being nothing behind it"
    (Some "quit")
    (walked [ key ConsoleKey.Escape; letter '7' ])


let private pressed press sitters =
    match walking (Menu.seats playing sitters Reach.ajar) [ press ] with
    | Some line ->
        match chosen line with
        | Ok(Menu.Sitting(changed, _)) -> changed
        | _ -> sitters
    | None -> sitters

let private walkingSeat times press =
    List.replicate times press
    |> List.fold (fun sitters press -> pressed press sitters) (Seating.here 3)

report "right walks a seat on to the machine" "easy you you" (Seating.line (walkingSeat 1 (letter 'd')))

report "and on again, through the machines and out the far side" "joins you you" (Seating.line (walkingSeat 4 (letter 'd')))

report
    "walking a seat right round comes back where it started"
    "you you you"
    (Seating.line (walkingSeat (List.length (Seating.all playing.Skills)) (letter 'd')))

report "and left from the first is the last" "joins you you" (Seating.line (walkingSeat 1 (letter 'a')))

report
    "the seat's own number walks it too, the same as turning it"
    (Seating.line (walkingSeat 1 (letter 'd')))
    (Seating.line (pressed (letter '1') (Seating.here 3)))


let private under sitters =
    (Menu.seats playing sitters Reach.ajar).Rows
    |> List.skip (List.length sitters)
    |> List.map (fun row -> row.Says)

report
    "a seating nobody is joining is dealt here, or read in a browser"
    [ "Deal"; "In a browser"; "How it is reached" ]
    (under (Seating.here 2))

report
    "and one somebody is joining is a table to open, and nothing else"
    [ "Open the table"; "How it is reached" ]
    (under (Seating.hosting 2))

report
    "picking the row that opens it opens exactly the seating on the screen"
    (Ok("host", "you hard joins", None))
    (dealing (
        chosen (
            walking (Menu.seats playing [ Here; Machine "hard"; Elsewhere ] Reach.ajar) [ letter '4' ]
            |> Option.defaultValue ""
        )
    ))


report
    "and exactly the reach it was holding"
    (Ok(Some "port:5000 word:kbd4-9mtx-7rfp behind"))
    (reaching (
        chosen (
            walking
                (Menu.seats
                    playing
                    (Seating.hosting 2)
                    { Reach.locked "kbd4-9mtx-7rfp" with
                        Wrapping = Ahead })
                [ letter '3' ]
            |> Option.defaultValue ""
        )
    ))


let private settling presses reach =
    match walking (Menu.reaches "kbd4-9mtx-7rfp" (Seating.hosting 2) reach) presses with
    | Some line ->
        match chosen line with
        | Ok(Menu.Reaching(_, changed)) -> changed
        | _ -> reach
    | None -> reach

report
    "the door walks open, and back to the word it was holding"
    [ "port:5000 open clear"; "port:5000 word:kbd4-9mtx-7rfp clear" ]
    [ Reach.line (settling [ letter '1' ] (Reach.locked "kbd4-9mtx-7rfp"))
      Reach.line (settling [ letter '1' ] (settling [ letter '1' ] (Reach.locked "kbd4-9mtx-7rfp"))) ]

report
    "and what carries it walks from the clear to behind whatever holds the certificate"
    "port:5000 word:kbd4-9mtx-7rfp behind"
    (Reach.line (settling [ letter 's'; letter 'd' ] (Reach.locked "kbd4-9mtx-7rfp")))


let private typed row rest reach =
    match
        walking
            (Menu.reaches "kbd4-9mtx-7rfp" (Seating.hosting 2) reach)
            ([ row ] @ (rest |> Seq.map letter |> List.ofSeq) @ [ key ConsoleKey.Enter ])
    with
    | Some line ->
        match chosen line with
        | Ok(Menu.Reaching(_, changed)) -> Reach.line changed
        | Ok _ -> "that was not the screen it came back to"
        | Error problem -> problem
    | None -> "nothing came back"

report
    "the port is typed, and lands on the end of the line it was already holding"
    "port:8443 word:kbd4-9mtx-7rfp clear"
    (typed (letter '3') "8443" (Reach.locked "kbd4-9mtx-7rfp"))

report
    "and so is the address players are told"
    "port:5000 word:kbd4-9mtx-7rfp clear at:stones.example.org"
    (typed (letter '4') "stones.example.org" (Reach.locked "kbd4-9mtx-7rfp"))

report
    "and a port nobody has is refused there, in the words it was typed in"
    true
    ((typed (letter '3') "70000" (Reach.locked "kbd4-9mtx-7rfp")).Contains "is not a port")


let private colours = settings standard

let private FirstSlot = [ 1 ]

let private walkedRight times palette =
    List.replicate times (letter 'd')
    |> List.fold
        (fun palette press ->
            match walkingAt FirstSlot (settings palette) [ press ] with
            | Some line ->
                match Options.chooseVideo palette line with
                | Ok(Options.Changed changed) -> changed
                | _ -> palette
            | None -> palette)
        palette

let private along steps =
    let names = Palette.shades |> List.map (fun shade -> shade.Name)

    let at =
        names
        |> List.tryFindIndex (fun name -> name = (Palette.shadeOf "red" standard).Name)
        |> Option.defaultValue 0

    names[((at + steps) % names.Length + names.Length) % names.Length]

report "right walks a slot on to the next colour" (Some $"red {along 1}") (walkingAt FirstSlot colours [ letter 'd' ])

report
    "and left to the one before, which from the first is the last"
    (Some $"red {along -1}")
    (walkingAt FirstSlot colours [ letter 'a' ])

report
    "walking right round the colours comes back where it started"
    [ along 1; along 0 ]
    [ (Palette.shadeOf "red" (walkedRight 1 standard)).Name
      (Palette.shadeOf "red" (walkedRight (List.length Palette.shades) standard)).Name ]


report "right walks the top row on to the next way of drawing" (Some "view rich") (walking colours [ letter 'd' ])


let private wandered screen keys =
    let rec next standing keys =
        match keys with
        | [] -> Keys.path standing
        | key :: rest ->
            match Keys.answer Keymap.standard key standing with
            | Keys.Steering standing
            | Keys.Scrolling(standing, _) -> next standing rest
            | Keys.Answered(_, standing) -> Keys.path standing

    next (Keys.standing (Keys.steered screen) []) keys

report
    "and the cursor comes back where it was left, however deep it went"
    [ 3 ]
    (wandered colours [ letter 's'; letter 's'; letter 's'; letter 'd' ])


// --- staying where you are when a row is taken --------------------------------------------------
//
// A place is a path down through the screens, not a row on the first of them. Answering a line used
// to hand back only that first row, so taking anything on a list one deep put whoever took it back
// out at the top: a list of things to tick was a list you were thrown off every time you ticked one.

let private ticking: Keys.Screen =
    let thing at =
        Keys.sends (Keys.nth at) $"thing {at}" "" $"take {at}"

    { Title = "Everything there is"
      Prose = []
      Rows = [ for at in 0..11 -> thing at ]
      Note = []
      Backs = None }

let private outer: Keys.Screen =
    { Title = "The first screen"
      Prose = []
      Rows =
        [ Keys.sends (Some '1') "Something" "taken here and now" "one"
          Keys.opens (Some '2') "A list" "everything there is" ticking ]
      Note = []
      Backs = None }

report
    "taking a row on a list one deep leaves you standing on that row of that list"
    [ 1; 2 ]
    (wandered
        outer
        [ letter 's' // onto 'A list'
          key ConsoleKey.Enter // into it
          letter 's'
          letter 's' // onto its third row
          key ConsoleKey.Enter ]) // and take it

report
    "and standing there again is standing on the same row of the same list"
    (Some "thing 2", "Everything there is")
    (let standing = Keys.standing (Keys.steered outer) [ 1; 2 ]
     let showing, at = Keys.facing standing
     showing.Rows |> List.tryItem at |> Option.map (fun row -> row.Says), showing.Title)

report
    "a path deeper than the screens now go stops where they do rather than throwing"
    (0, "The first screen")
    (let standing = Keys.standing (Keys.steered outer) [ 0; 4; 4 ]
     let showing, at = Keys.facing standing
     at, showing.Title)

report
    "and a row that is no longer there is the first one, not a crash"
    0
    (Keys.standing (Keys.steered outer) [ 99 ] |> Keys.facing |> snd)

report
    "a row taken by its digit leaves you on that row too, and on the row of the list that opened it"
    [ 1; 2 ]
    (wandered outer [ letter '2'; letter '3' ])

let private choosing: Keys.Screen =
    { ticking with
        Title = "One of these"
        Rows = ticking.Rows |> List.map Keys.leaving }

let private choices: Keys.Screen =
    { outer with
        Rows =
            [ Keys.sends (Some '1') "Something" "taken here and now" "one"
              Keys.opens (Some '2') "A choice" "one thing of many" choosing ] }

report
    "taking a row that leaves goes back out to the board, on the row that opened its list"
    [ 1 ]
    (wandered choices [ letter '2'; letter 's'; key ConsoleKey.Enter ])

report "and taking it by its digit does the same" [ 1 ] (wandered choices [ letter '2'; letter '3' ])


// --- the page and the seal ----------------------------------------------------------------------
//
// Facts about the whole board rather than any list on it, so they answer from however deep
// somebody has walked.

let private deeper: Keys.Screen =
    { Title = "Further out still"
      Prose = []
      Rows = [ Keys.opens (Some '1') "The first screen" "and everything under it" outer ]
      Note = []
      Backs = None }

let private sealing board =
    { Keys.steered board with
        Pages = Some(sprintf "page %d")
        Seals = Some "ready" }

let private onBoard board at keys =
    walkingWith Keymap.standard board at keys

report
    "the seal letter asks before it seals, and pressing it again seals"
    (Some "ready")
    (onBoard (sealing outer) [] [ letter 'r'; letter 'r' ])

report
    "and Enter answers the question the same way"
    (Some "ready")
    (onBoard (sealing outer) [] [ letter 'r'; key ConsoleKey.Enter ])

report
    "anything else is a no, and the prompt is shut again"
    (Some "one")
    (onBoard (sealing outer) [] [ letter 'r'; letter 'x'; key ConsoleKey.Enter ])

report
    "and the key that said no is used up saying it rather than also moving the mark"
    (Some "one")
    (onBoard (sealing outer) [] [ letter 'r'; letter 's'; key ConsoleKey.Enter ])

report
    "the seal letter does nothing where the board has nothing to seal"
    (Some "one")
    (walking outer [ letter 'r'; letter 'r'; key ConsoleKey.Enter ])

report
    "the page turns from three lists deep, both ways"
    [ Some "page 1"; Some "page -1" ]
    [ onBoard (sealing deeper) [ 0; 1; 2 ] [ letter 'e' ]
      onBoard (sealing deeper) [ 0; 1; 2 ] [ letter 'q' ] ]

report
    "and the page letters do nothing where the board has no pages"
    (Some "one")
    (walking outer [ letter 'q'; letter 'e'; key ConsoleKey.Enter ])

let private hinted keymap board at keys =
    let rec next standing keys =
        match keys with
        | [] -> Keys.prompt 200 keymap false standing
        | key :: rest ->
            match Keys.answer keymap key standing with
            | Keys.Steering standing
            | Keys.Scrolling(standing, _) -> next standing rest
            | Keys.Answered(line, _) -> [ $"answered '{line}'" ]

    next (Keys.standing board at) keys

report
    "the hint under a plain list names moving and typing, and nothing that would do nothing"
    [ "  w s move   space to type"; "> " ]
    (hinted Keymap.standard (Keys.steered outer) [] [])

report
    "and a list with a row that turns names turning"
    [ "  w s move   a d turn   space to type"; "> " ]
    (hinted Keymap.standard (Keys.steered front) [] [])

report
    "and a board with pages and a seal names those, from however deep"
    [ "  w s move   q e page   r ready   space to type"; "> " ]
    (hinted Keymap.standard (sealing deeper) [ 0; 1 ] [])

report
    "the hint names the letters as this keyboard has them"
    [ "  j s move   space to type"; "> " ]
    (hinted remapped (Keys.steered outer) [] [])

report
    "asking before sealing says what will seal it, and what will not"
    [ "  Ready? r or Enter seals it, anything else does not."; "> " ]
    (hinted Keymap.standard (sealing outer) [] [ letter 'r' ])

report
    "and while a line is typed the line is all there is"
    [ "> go_" ]
    (hinted Keymap.standard (sealing outer) [] ([ key ConsoleKey.Spacebar ] @ spelt "go"))

// A board that shows its own rows: two short rows of things to point at, b2 pointed at, and two
// actions on it with their digits drawn beside them on the board.
let private point row column here : Keys.Point =
    { At = (row, column)
      Line = $"at {row}{column}"
      Here = here }

let private pointable =
    { Keys.steered
          { Title = "b2"
            Prose = []
            Rows =
              [ Keys.sends (Some '1') "Search" "" "search"
                Keys.sends (Some '2') "Go" "" "go b2" ]
            Note = []
            Backs = Some "rub out" } with
        Seals = Some "ready"
        Pages = Some(sprintf "page %d")
        Shown = true
        Points =
            [ point 1 1 false
              point 1 3 false
              point 1 5 false
              point 2 2 true
              point 2 4 false ] }

report
    "on a board that shows its own rows, the letters point: up to the nearest above, down to nothing"
    [ Some "at 11"; None ]
    [ onBoard pointable [] [ letter 'w' ]; onBoard pointable [] [ letter 's' ] ]

report
    "and left and right along the same row, and no further than its end"
    [ Some "at 24"; None ]
    [ onBoard pointable [] [ letter 'd' ]; onBoard pointable [] [ letter 'a' ] ]

report "a digit still does what its row says" (Some "go b2") (onBoard pointable [] [ letter '2' ])

report
    "Enter asks to seal, with no marked row to take, and Enter again seals"
    (Some "ready")
    (onBoard pointable [] [ key ConsoleKey.Enter; key ConsoleKey.Enter ])

report "and Escape sends the way out the board names" (Some "rub out") (onBoard pointable [] [ key ConsoleKey.Escape ])

report
    "the hint under it names pointing, the digits, sealing, the way out and the pages"
    [ "  wasd point   1-2 do   Enter ready   Esc rub out   q e page   space to type"
      "> " ]
    (hinted Keymap.standard pointable [] [])

report
    "and nothing pointed at yet, a step points at the first thing there is"
    (Some "at 11")
    (onBoard
        { pointable with
            Points = pointable.Points |> List.map (fun point -> { point with Here = false }) }
        []
        [ letter 's' ])

let private ordering =
    { pointable with
        Units = Some "unit summon" }

report
    "the unit letter sends the line the board says picks the next unit, and does nothing where there is none"
    [ Some "unit summon"; Some "search" ]
    [ onBoard ordering [] [ letter 'f' ]
      onBoard pointable [] [ letter 'f'; letter '1' ] ]

report
    "and the hint names it only where there is a next unit"
    [ "  wasd point   1-2 do   Enter ready   f unit   Esc rub out   q e page   space to type"
      "> " ]
    (hinted Keymap.standard ordering [] [])

report
    "a browser is sent such a board as it was drawn, with no panel of rows added"
    "<main id=\"screen\"><p>the board</p></main>"
    (Page.steered "<main id=\"screen\"><p>the board</p></main>" pointable)

// The four page keys that scroll a board are fixed, like Enter and Escape, and two letters scroll
// it too. Each answers with a scroll for the screen to make of it: only the screen knows how tall
// the window is.
let private scrolledBy (standing: Keys.Standing) press =
    match Keys.answer Keymap.standard press standing with
    | Keys.Scrolling(_, scroll) -> Ok scroll
    | Keys.Steering standing -> Error standing.Prompt
    | Keys.Answered(line, _) -> Error(Keys.Open line)

let private scrollKeys =
    [ ConsoleKey.PageDown; ConsoleKey.PageUp; ConsoleKey.Home; ConsoleKey.End ]
    |> List.map key

let private typingAb =
    { Keys.standing (Keys.steered outer) [] with
        Prompt = Keys.Open "ab" }

report
    "page down and page up scroll a board a windowful, and home and end to its head and foot"
    [ Ok(Keys.Windowful 1); Ok(Keys.Windowful -1); Ok Keys.Head; Ok Keys.Foot ]
    (scrollKeys |> List.map (scrolledBy (Keys.standing (Keys.steered outer) [])))

report
    "and while a line is typed the page keys still scroll, being no letter of it, and home and end do not"
    [ Ok(Keys.Windowful 1)
      Ok(Keys.Windowful -1)
      Error(Keys.Open "ab")
      Error(Keys.Open "ab") ]
    (scrollKeys |> List.map (scrolledBy typingAb))

report
    "and the prompt over a board that was cut says so"
    [ "  PageUp PageDown scroll   Esc leaves the line"; "> ab_" ]
    (Keys.prompt 80 Keymap.standard true typingAb)

report
    "k scrolls a board down a windowful and i scrolls it up, as the page keys do"
    [ Ok(Keys.Windowful 1); Ok(Keys.Windowful -1) ]
    ([ letter 'k'; letter 'i' ]
     |> List.map (scrolledBy (Keys.standing (Keys.steered outer) [])))

report
    "and while a line is typed they are letters like any other"
    [ Error(Keys.Open "abk"); Error(Keys.Open "abi") ]
    ([ letter 'k'; letter 'i' ] |> List.map (scrolledBy typingAb))

report
    "and a board cut to the window names the letters that scroll it, as this keyboard has them"
    [ [ "  w s move   i k scroll   space to type"; "> " ]
      [ "  w s move   u j scroll   space to type"; "> " ] ]
    ([ Keymap.standard
       Keymap.bound [ (Above, "u"); (Below, "j") ] |> Result.defaultWith failwith ]
     |> List.map (fun keymap -> Keys.prompt 200 keymap true (Keys.standing (Keys.steered outer) [])))

// A line the terminal wraps for itself is two lines counted as one, and the top of the board is
// what pays for it: the longest hint there is pushed the turn off the window.
report
    "a hint too long for the window folds between two keys, and every line of it fits"
    [ "  w s move   i k scroll"; "  space to type"; "> " ]
    (Keys.prompt 30 Keymap.standard true (Keys.standing (Keys.steered outer) []))

report
    "and a line typed longer than the window shows the end it is being typed at, on one line"
    [ "> ...qrstuvwxyz_" ]
    (Keys.prompt
        16
        Keymap.standard
        false
        { Keys.standing (Keys.steered outer) [] with
            Prompt = Keys.Open "abcdefghijklmnopqrstuvwxyz" })

report
    "a row with more to say than there is room for says it beside its name"
    [ "  -> 1  one  what this one does is"; "             a long thing to say" ]
    ((Keys.draw
        34
        (Some 0)
        { Title = "Long"
          Prose = []
          Note = []
          Backs = None
          Rows = [ Keys.sends (Some '1') "one" "what this one does is a long thing to say" "one" ] })
         .Split
         '\n'
     |> Array.map (fun line -> line.TrimEnd())
     |> Array.filter (fun line -> line <> "" && not (line.StartsWith "="))
     |> List.ofArray)

// The edge of a box is one word with no space in it. Left whole it ran past a window made narrower, and
// what the terminal wrapped of it stayed there under the next screen.
report
    "a word longer than the window is broken at its edge, and nothing of it is lost"
    [ "  ab"; "  ----------"; "  ---- cd" ]
    (Scene.folded 12 ("  ab " + String.replicate 14 "-" + " cd"))

report
    "and one with colours in it is broken by what is seen of it, and never inside a colour"
    [ "\027[31m-----\027[0m\027[32m"; "---\027[0m" ]
    (Scene.foldedBy
        (fun line -> Text.RegularExpressions.Regex.Replace(line, "\027\[[0-9;]*m", "").Length)
        5
        "\027[31m-----\027[0m\027[32m---\027[0m")

// --- a screen of bare names, drawn in columns ---------------------------------------------------

/// The most rows any one line of a drawn screen carries.
let private abreast room screen =
    (Keys.draw room (Some 0) screen).Split '\n'
    |> Array.map (fun line ->
        line.Split([| "thing " |], StringSplitOptions.None)
        |> Array.length
        |> fun pieces -> pieces - 1)
    |> Array.fold max 0

report "a screen whose rows have nothing to say about them is drawn in columns" 3 (abreast 100 ticking)

report
    "and every one of its rows is drawn, wherever it was put"
    [ for at in 0..11 -> $"thing {at}" ]
    (let drawn = Keys.draw 100 (Some 0) ticking

     [ for at in 0..11 do
           if drawn.Contains $"thing {at}" then yield $"thing {at}" ])

report "and a window with no room for two columns is given one" 1 (abreast 20 ticking)

/// The same list of names, with a word said about each. As many rows and as short, so the only
/// thing between it and columns is the rule.
let private spoken: Keys.Screen =
    { ticking with
        Rows = ticking.Rows |> List.map (fun row -> { row with Does = "and what it does" }) }

report "and a screen with anything said beside a row stays one to a line" 1 (abreast 100 spoken)


// --- the letters that steer ---------------------------------------------------------------------

let private refused said =
    match Keymap.bound said with
    | Ok _ -> "taken"
    | Error problem -> problem

report
    "the usual letters are w s a d q e r i k f, in the order the keyboard page lists them"
    [ 'w'; 's'; 'a'; 'd'; 'q'; 'e'; 'r'; 'i'; 'k'; 'f' ]
    (Keymap.all |> List.map (fun key -> Keymap.letter key Keymap.standard))

report
    "one letter cannot do two things, and the refusal says which two"
    "'s' cannot both move up and move down. Give one of them another letter."
    (refused [ (Up, "s") ])

report
    "there are ten keys to move, and a settings file holds a line for each, read back as written"
    (10, [ "key above u"; "key below j"; "key unit f" ], [])
    (let settings, problems = Settings.read "key above u\nkey below j"

     let kept =
         Settings.write settings
         |> Settings.read
         |> fst
         |> Settings.keymap
         |> Keymap.lines

     List.length kept, List.skip 7 kept, problems)

report
    "and a scrolling letter another key holds is refused like any other"
    "'w' cannot both move up and scroll the board up. Give one of them another letter."
    (refused [ (Above, "w") ])

report "a key is one letter, not two" "'ww' cannot move up: a key is one letter, from a to z." (refused [ (Up, "ww") ])

report
    "and not a number, a space or anything else that is not a letter"
    [ "'5' cannot move up: a key is one letter, from a to z."
      "' ' cannot move up: a key is one letter, from a to z."
      "';' cannot move up: a key is one letter, from a to z." ]
    [ refused [ (Up, "5") ]; refused [ (Up, " ") ]; refused [ (Up, ";") ] ]

report
    "swapping two keys is read the same whichever is said first"
    [ Ok('s', 'w'); Ok('s', 'w') ]
    ([ [ Up, "s"; Down, "w" ]; [ Down, "w"; Up, "s" ] ]
     |> List.map (fun said ->
         Keymap.bound said
         |> Result.map (fun keymap -> Keymap.letter Up keymap, Keymap.letter Down keymap)))

report
    "a capital is read as the letter it is, both when it is bound and when it is pressed"
    (Some Up)
    (Keymap.bound [ (Up, "J") ] |> Result.toOption |> Option.bind (Keymap.keyOf 'J'))

report
    "turning a key walks it past the letters the others hold"
    [ 'g'; 'c' ]
    [ Keymap.letter Right (Keymap.next Right 1 Keymap.standard)
      Keymap.letter Right (Keymap.next Right -1 Keymap.standard) ]

report
    "and round from z to a"
    'b'
    (match Keymap.bound [ (Up, "z") ] with
     | Ok keymap -> Keymap.letter Up (Keymap.next Up 1 keymap)
     | Error _ -> '?')

report
    "a key is named by the word settings.txt uses for it"
    ([ for key in Keymap.all -> Some key ], None)
    ([ for key in Keymap.all -> Keymap.ofWord (Keymap.word key) ], Keymap.ofWord "sideways")

finish ()
