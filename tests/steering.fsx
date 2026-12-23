// The rows a game steers by, as a browser draws them: things to tap, each sending a line the game
// already reads. None of the eight games here steers - every one says `None` - so the rows are
// built by hand, over noughts and crosses, and the table is handed a copy of that game that offers
// them. What is held is the page's side alone: that every control sends exactly the line its row
// stands for, by the same `/say` a typed line goes by, and that a seat is drawn its rows inside
// every board it is sent and nobody else is drawn them at all.

#load "Noughts.fsx"
#load "Conforms.fsx"

open System
open System.Xml
open Prototyping.Engine
open Prototyping.Table
open Prototyping.Net
open Checks
open Noughts


// --- the rows ------------------------------------------------------------------------------------

let private bottom: Keys.Screen =
    { Title = "The bottom row"
      Prose = []
      Rows = [ Keys.sends None "Bottom left" "" "7"; Keys.sends None "Bottom right" "" "9" ]
      Note = []
      Backs = None }

let private corners: Keys.Screen =
    { Title = "A corner"
      Prose = [ "Four of them, and two are further down." ]
      Rows =
        [ Keys.sends (Some '1') "Top left" "" "1"
          Keys.sends (Some '2') "Top right" "" "3"
          Keys.opens (Some '3') "Further down" "the bottom two" bottom ]
      Note = []
      Backs = Some "board" }

let private rows (seat: PlayerId) : Keys.Steered =
    { Screen =
        { Title = $"{noughts.Seat seat} to play"
          Prose = [ "Take a square." ]
          Rows =
            [ Keys.sends (Some '1') "The centre" "the square every line but four runs through" "5"
              Keys.opens (Some '2') "A corner" "one of four" corners
              Keys.types (Some '3') "Somewhere else" "say which" "place "
              Keys.sends (Some '4') "An edge" "" "2"
              |> Keys.turning (fun by -> if by < 0 then "4" else "6") ]
          Note = [ "The digits are for a keyboard." ]
          Backs = Some "notes" }
      Pages = Some(fun by -> if by < 0 then "history" else "help")
      Seals = Some "place 8"
      Shown = false
      Points = []
      Units = None }

/// Noughts and crosses with rows to steer, for whoever is to play and for nobody else.
let private steering =
    { noughts with
        Steering =
            fun _ _ seat model ->
                let state = Model.state model

                if noughts.Rules.Over state || noughts.Rules.Active state <> seat then None else Some(rows seat) }

let private dealt =
    Update.start noughts.Rules 2 0UL |> Result.toOption |> Option.get

let private first = noughts.Rules.Active(Model.state dealt)

let private second = Seat.at 2

let private board = "<main id=\"screen\"><p>the board</p></main>"

let private drawn = Page.steered board (rows first)


// --- reading what was drawn ----------------------------------------------------------------------

let private parsed (markup: string) =
    let document = XmlDocument()
    use reader = new XmlTextReader(new IO.StringReader(markup), Namespaces = false)
    document.Load reader
    document.DocumentElement

let rec private within (element: XmlElement) : XmlElement list =
    element
    :: [ for child in element.ChildNodes do
             match child with
             | :? XmlElement as child -> yield! within child
             | _ -> () ]

let private named tag (element: XmlElement) =
    within element |> List.filter (fun inner -> inner.Name = tag)

let private classed (name: string) (element: XmlElement) =
    (element.GetAttribute "class").Split ' ' |> Array.contains name

let private onClick (element: XmlElement) = element.GetAttribute "data-on:click"

let private hasPanel (markup: string) = markup.Contains "class=\"steer\""

let private screens console (posts: Post list) =
    posts
    |> List.choose (fun post ->
        match post.Say with
        | ToPlayer.Screen text when post.To = console -> Some text
        | _ -> None)


// --- a panel, drawn ------------------------------------------------------------------------------

let private whole = "board with its rows inside it", Page.Screen, drawn

Conforms.patched [ whole ]

let private root = parsed drawn

report
    "the panel is drawn inside the board, after it, so one patch carries both"
    [ "p"; "section" ]
    [ for child in root.ChildNodes -> child.Name ]

report
    "every button posts exactly its row's line, in the order they are drawn, and the row that writes the beginning of a line posts nothing"
    [ "5"
      "1"
      "3"
      "7"
      "9"
      "4"
      "2"
      "6"
      "history"
      "help"
      "notes"
      "place 8" ]
    (Conforms.posted drawn)

let private headings =
    [ yield (named "h2" root |> List.head).InnerText
      for note in named "p" root |> List.filter (classed "note") -> note.InnerText ]

report "the screen's title is a heading" $"{noughts.Seat first} to play" (List.head headings)

report
    "and its prose and its note are quiet lines beside it"
    true
    (List.contains "Take a square." headings
     && List.contains "The digits are for a keyboard." headings)

let private opened =
    named "details" root
    |> List.filter (fun details -> not (classed "seal" details))

report
    "a row that opens a list is a <details>, named for the way down to it, that keeps itself open through a redraw"
    [ "steer-1", "open"; "steer-1-2", "open" ]
    [ for details in opened -> details.GetAttribute "id", details.GetAttribute "data-preserve-attr" ]

report
    "its summary is the row, what it is called and what it does"
    "A cornerone of four"
    ((named "summary" (List.head opened) |> List.head).InnerText)

report
    "and inside it is the list it opens, two deep where that one opens another"
    [ [ "1"; "3"; "7"; "9" ]; [ "7"; "9" ] ]
    [ for details in opened -> Conforms.posted details.OuterXml ]

report
    "the same rows drawn again are given the same names, so a redraw finds the one that was open"
    (opened |> List.map (fun details -> details.GetAttribute "id"))
    (named "details" (parsed (Page.steered board (rows first)))
     |> List.filter (fun details -> not (classed "seal" details))
     |> List.map (fun details -> details.GetAttribute "id"))

let private writes =
    named "button" root
    |> List.filter (fun button -> (onClick button).Contains "decodeURIComponent")

report
    "a row that writes the beginning of a line puts it in the box and hands the box the keyboard, and sends nothing"
    [ $"$line = decodeURIComponent('place%%20'); document.getElementById('{Page.Box}').focus()" ]
    (writes |> List.map onClick)

let private leavers =
    let choice: Keys.Screen =
        { Title = "One of these"
          Prose = []
          Rows = [ Keys.leaving (Keys.sends (Some '1') "This one" "" "take this") ]
          Note = []
          Backs = None }

    named
        "button"
        (parsed (
            Page.steered
                board
                (Keys.steered
                    { choice with
                        Title = "The board"
                        Rows = [ Keys.opens (Some '1') "A choice" "" choice ] })
        ))
    |> List.filter (classed "pick")

report
    "a row that leaves shuts every list it was picked from and posts its line"
    [ "[...document.querySelectorAll('details[open]')].filter(d => d.contains(el)).forEach(d => d.open = false); @post('/say?line=take%20this')" ]
    (leavers |> List.map onClick)

report
    "and the box it hands the keyboard to is on the page"
    true
    ((Page.page noughts.Page standard).Contains $"id=\"{Page.Box}\"")

let private turned =
    named "li" root
    |> List.filter (fun row -> named "button" row |> List.exists (classed "turn"))

report
    "a row that turns has a button either side of it, back and on"
    [ [ "4"; "2"; "6" ] ]
    [ for row in turned -> Conforms.posted row.OuterXml ]

let private seal = named "details" root |> List.filter (classed "seal")

report
    "the seal is behind a <details> of its own, which a redraw lets shut"
    [ "" ]
    [ for details in seal -> details.GetAttribute "data-preserve-attr" ]

report
    "and its line is posted from in there and from nowhere else"
    [ "place 8" ]
    (seal |> List.collect (fun details -> Conforms.posted details.OuterXml))

report
    "with nothing to turn, back out of or seal, the panel draws none of them"
    [ "5"; "1"; "3"; "7"; "9"; "2" ]
    (Conforms.posted (
        Page.steered
            board
            { Keys.steered
                  { (rows first).Screen with
                      Backs = None
                      Rows = (rows first).Screen.Rows |> List.map (fun row -> { row with Turns = None }) } with
                Seals = None }
    ))

report "and nothing on it asks the client for anything it does not have" [] (Conforms.strange drawn)


// --- what is written, and what is only shown ------------------------------------------------------

let private awkward = "it's \"<b>bold</b>\" & 'quoted'"

let private odd =
    Page.steered
        board
        { Keys.steered
              { Title = awkward
                Prose = [ awkward ]
                Rows =
                  [ Keys.sends None awkward awkward awkward
                    Keys.types None awkward "" awkward
                    Keys.opens
                        None
                        awkward
                        awkward
                        { (rows first).Screen with
                            Title = awkward } ]
                Note = []
                Backs = None } with
            Seals = Some awkward }

report "a row whose words are quotes, brackets and apostrophes is still well-formed markup" true (Conforms.parses odd)

report "and none of what it says arrives as markup" false (odd.Contains "<b>")

report "and its title reads as it was written" awkward ((named "h2" (parsed odd) |> List.head).InnerText)

report "a line with all of those in it is posted exactly" [ awkward; awkward ] (Conforms.posted odd |> List.filter ((=) awkward))

report
    "and written into the box exactly, escaped so nothing in it ends the expression early"
    [ $"$line = decodeURIComponent('{Uri.EscapeDataString awkward}'); document.getElementById('{Page.Box}').focus()" ]
    (named "button" (parsed odd)
     |> List.filter (fun button -> button.InnerText.StartsWith awkward)
     |> List.filter (fun button -> (onClick button).Contains "decodeURIComponent")
     |> List.map onClick)

report "with no apostrophe left in what is escaped" false ((Uri.EscapeDataString awkward).Contains "'")

report
    "a board that is not one <main> still has its rows, on the end, rather than losing them"
    true
    ((Page.steered "<div>a board</div>" (rows first)).StartsWith "<div>a board</div><section")


// --- which boards are sent them --------------------------------------------------------------------

report
    "a terminal is sent the board alone, since it walks the same rows with its letters"
    (plain.Board Margins.all first dealt)
    (Playable.board steering plain Margins.all first dealt)

report
    "a browser at a game with no rows is sent the board alone"
    (asPage.Board Margins.all first dealt)
    (Playable.board noughts asPage Margins.all first dealt)

report
    "a browser at a game with rows for this seat is sent the board with them inside it"
    (Page.steered (asPage.Board Margins.all first dealt) (rows first))
    (Playable.board steering asPage Margins.all first dealt)

report
    "and a seat the game has none for is sent the board alone"
    (asPage.Board Margins.all second dealt)
    (Playable.board steering asPage Margins.all second dealt)


let private sits console token view lobby =
    Lobby.join console token None view lobby

let filling, filled = Lobby.opened steering dealt [] |> sits "one" "tok-one" asPage

report "a table still filling draws the first to sit down no rows" [ false ] (screens "one" filled |> List.map hasPanel)

let full, joined = filling |> sits "two" "tok-two" asPage

report "once it is full, the seat to play is drawn its rows" [ true ] (screens "one" joined |> List.map hasPanel)

report "and the seat waiting for it is drawn none" [ false ] (screens "two" joined |> List.map hasPanel)

let _, turnedAway = full |> sits "three" "tok-three" asPage

report "a page that finds every seat taken is drawn no board at all, and so no rows" [] (screens "three" turnedAway)

let private tapped =
    let board = screens "one" joined |> List.head

    Conforms.posted (board.Substring(board.IndexOf "<section class=\"steer\""))
    |> List.head

let afterTap, moved = Lobby.said "one" tapped full

let afterTyping, _ = Lobby.said "one" "5" full

report
    "a tap sends the line its row stands for, and the game is where typing that line would have left it"
    (plain.Board Margins.none second (Lobby.model afterTyping))
    (plain.Board Margins.none second (Lobby.model afterTap))

report
    "and the next board is drawn with the next seat's rows, and the last seat's taken away"
    ([ false ], [ true ])
    (screens "one" moved |> List.map hasPanel, screens "two" moved |> List.map hasPanel)

report
    "the rows are the ones for the seat they are drawn to"
    true
    (screens "two" moved |> List.head |> mentions $"{noughts.Seat second} to play")

let _, atATerminal =
    Lobby.opened steering dealt []
    |> sits "one" "tok-one" plain
    |> fst
    |> sits "two" "tok-two" asPage

report
    "a terminal at the same table is drawn none, even at the seat to play"
    [ false ]
    (screens "one" atATerminal |> List.map hasPanel)


let private reading view =
    { Margins = Margins.all
      Hushed = false
      View = view }

let hotSeat, sat =
    Solo.opened steering "s" dealt |> Solo.watching "page" (reading asPage)

report
    "one page playing every seat is drawn the rows for whoever is to play"
    [ true ]
    (screens "page" sat |> List.map (mentions $"{noughts.Seat first} to play"))

let _, playedOn, _ = Solo.said (fun () -> "afresh") "page" "5" hotSeat

report
    "and after a move, the next seat's"
    [ true ]
    (screens "page" playedOn |> List.map (mentions $"{noughts.Seat second} to play"))

report
    "a terminal watching the same game is drawn none"
    [ false ]
    (Solo.opened steering "s" dealt
     |> Solo.watching "keyboard" (reading plain)
     |> snd
     |> screens "keyboard"
     |> List.map hasPanel)


// The whole contract, held for a game that steers: everything it asks of every game's page now
// meets the rows as well.
Conforms.against steering 2 [ "5"; "1"; "9"; "3" ]



// --- a console at another machine ----------------------------------------------------------------

// A board's rows go to it as text, and what matters of them is that every key sends there what it
// sends here. So the two are walked by the same keys and asked what they answered.
let private pressed letter =
    ConsoleKeyInfo(letter, ConsoleKey.None, false, false, false)

let private entered = ConsoleKeyInfo('\r', ConsoleKey.Enter, false, false, false)

let private escaped = ConsoleKeyInfo('\027', ConsoleKey.Escape, false, false, false)

let private answering (board: Keys.Steered) keys =
    let rec next (standing: Keys.Standing) keys =
        match keys with
        | [] -> Error standing.Prompt
        | key :: rest ->
            match Keys.answer Keymap.standard key standing with
            | Keys.Answered(line, standing) -> Ok(line, Keys.path standing)
            | Keys.Steering standing
            | Keys.Scrolling(standing, _) -> next standing rest

    next (Keys.standing board []) keys

let private walks =
    [ [ pressed '1' ]
      [ pressed '2'; pressed '2' ]
      [ pressed '2'; pressed '3'; pressed 's'; entered ]
      [ pressed '3' ]
      [ pressed 's'; pressed 's'; pressed 's'; pressed 'd' ]
      [ pressed 'w'; pressed 'a' ]
      [ pressed 'q' ]
      [ pressed 'e' ]
      [ pressed 'r'; entered ]
      [ pressed 'f' ]
      [ pressed '2'; escaped; escaped ] ]

let private there board =
    Carried.write board |> Carried.read |> Option.get

report
    "rows sent to another machine answer every key there as they do here"
    (walks |> List.map (answering (rows first)))
    (walks |> List.map (answering (there (rows first))))

let private pointed: Keys.Steered =
    { rows first with
        Shown = true
        Units = Some "unit"
        Points =
            [ { At = 1, 1
                Line = "at 1"
                Here = true }
              { At = 1, 2
                Line = "at 2"
                Here = false } ] }

report
    "and so do the things a board is pointed at, and its next unit"
    [ Ok("at 2", [ 0 ]); Ok("unit", [ 0 ]); Ok("5", [ 0 ]) ]
    ([ 'd'; 'f'; '1' ]
     |> List.map (fun key -> answering (there pointed) [ pressed key ]))

report
    "text that is no board is a board with no rows"
    [ true; true; true ]
    ([ ""; "null"; "{\"Screen\":" ]
     |> List.map (fun text -> (Carried.read text).IsNone))

let private rich =
    Playable.byName AtATerminal (Playable.standard steering) steering "rich"
    |> Result.defaultWith failwith

let private steered console (posts: Post list) =
    posts
    |> List.choose (fun post ->
        match post.Say with
        | ToPlayer.Steered(text, rows) when post.To = console -> Some(text, rows)
        | _ -> None)

let private widest (text: string) =
    Text.RegularExpressions.Regex.Replace(text, "\027\[[0-9;]*m", "").Replace("\r", "").Split '\n'
    |> Array.map String.length
    |> Array.max

let private waiting, before =
    Lobby.opened steering dealt [] |> Lobby.window "one" 40

report "a console says how wide its window is before it sits down, and is answered nothing" [] before

let private alone, waits = waiting |> sits "one" "tok-one" rich

report
    "while the table fills it is sent the screen that says who is coming, which is no board to steer"
    (1, 0)
    (screens "one" waits |> List.length, steered "one" waits |> List.length)

let private both, begins = alone |> sits "two" "tok-two" rich

report
    "once it is full the console that said is sent its rows with the board, and the one that did not the board alone"
    ((1, 0), (0, 1))
    ((steered "one" begins |> List.length, screens "one" begins |> List.length),
     (steered "two" begins |> List.length, screens "two" begins |> List.length))

report
    "and that board is drawn no wider than the window"
    (true, true)
    (steered "one" begins |> List.forall (fst >> widest >> (fun wide -> wide <= 40)),
     screens "two" begins |> List.exists (widest >> fun wide -> wide > 40))

report
    "with the rows of the seat it was drawn for"
    [ Ok("5", [ 0 ]) ]
    (steered "one" begins
     |> List.map (fun (_, rows) -> answering (Carried.read rows |> Option.get) [ pressed '1' ]))

let private widened, redrawn = both |> Lobby.window "one" 60

report
    "a window made another size is sent a board that fits it, and nobody else is sent anything"
    ([ "one" ], true)
    (redrawn |> List.map (fun (post: Post) -> post.To),
     steered "one" redrawn
     |> List.forall (fst >> widest >> (fun wide -> wide > 40 && wide <= 60)))

report
    "a console with nothing to steer by is sent its board with no rows"
    [ "" ]
    (let _, posts = Lobby.said "one" "5" widened in steered "one" posts |> List.map snd)

report
    "drawing it another way and back keeps it to the window"
    true
    (let plainly, _ = Lobby.said "one" "view plain" widened
     let _, posts = Lobby.said "one" "view rich" plainly
     steered "one" posts |> List.forall (fst >> widest >> (fun wide -> wide <= 60)))

report
    "and a width nobody has is taken for one somebody might"
    [ true; true ]
    [ for said in [ -5; Int32.MaxValue ] ->
          let _, posts = both |> Lobby.window "one" said
          steered "one" posts |> List.forall (fun (text, _) -> text <> "") ]

finish ()
