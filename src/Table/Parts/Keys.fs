namespace Prototyping.Table

open System

module Keys =

    [<NoComparison; NoEquality>]
    type Pick =
        | Sends of string
        | Types of string
        | Opens of Screen

    and [<NoComparison; NoEquality>] Row =
        {
            Digit: char option

            Says: string
            Does: string
            Pick: Pick

            Turns: (int -> string) option

            /// Whether taking it goes back out to the board, for a list whose rows are one choice
            /// between them rather than things to tick: once one is chosen the list has been answered.
            Leaves: bool
        }

    and [<NoComparison; NoEquality>] Screen =
        { Title: string
          Prose: string list
          Rows: Row list
          Note: string list

          Backs: string option }

    let sends digit says does line =
        { Digit = digit
          Says = says
          Does = does
          Pick = Sends line
          Turns = None
          Leaves = false }

    let opens digit says does screen =
        { Digit = digit
          Says = says
          Does = does
          Pick = Opens screen
          Turns = None
          Leaves = false }

    let turning turn row = { row with Turns = Some turn }

    let leaving row = { row with Leaves = true }

    let types digit says does text =
        { Digit = digit
          Says = says
          Does = does
          Pick = Types text
          Turns = None
          Leaves = false }

    // Rows are numbered from 1 as they are read, and there is no tenth: 0 is the way out of every
    // screen, so a row that was handed it would answer the key meant for leaving. A screen with
    // more rows than digits walks the rest by moving the mark.
    let nth n =
        if n > 8 then None else Some(char (int '0' + n + 1))

    /// Moving off either end of a list comes round to the other. The doubled modulo is to bring a
    /// negative remainder back round, which .NET's does not do.
    let wrapped count at by = ((at + by) % count + count) % count

    let private moved by at (screen: Screen) =
        match List.length screen.Rows with
        | 0 -> 0
        | count -> wrapped count at by

    let private byDigit digit (screen: Screen) =
        screen.Rows |> List.tryFindIndex (fun row -> row.Digit = Some digit)

    [<Literal>]
    let private Marker = "->"

    /// The gap between one column of rows and the next; the fewest rows worth making a column out
    /// of, because three columns of two is a shape rather than a list; and the most columns there
    /// is any point in, since a list read left to right as well as down stops being read at all.
    [<Literal>]
    let private Gutter = 3

    [<Literal>]
    let private Fewest = 4

    [<Literal>]
    let private Most = 3

    /// How many rows go side by side.
    ///
    /// One, unless every row on the screen is a bare name. A row with something to say about it is a
    /// line of prose and belongs on a line of its own; a screen of nothing but names is a list of
    /// names, and a list of names is read in columns. A screen with a dozen short rows on it,
    /// drawn one to a line, is a dozen lines of a window that had something else to show.
    let private columns room (screen: Screen) wide =
        if screen.Rows |> List.exists (fun row -> row.Does <> "") then
            1
        else
            let fitting = max 1 ((room - 2) / (wide + Gutter))
            let worth = max 1 (List.length screen.Rows / Fewest)
            List.min [ fitting; worth; Most ]

    /// The narrowest what a row does is folded beside its name. With less than this, the whole row
    /// is folded as one line instead.
    [<Literal>]
    let private Beside = 20

    /// A screen, with the row at `at` marked. `room` is how wide it may be drawn: anything longer is
    /// folded, because a line the terminal wraps for itself is two lines counted as one, and the
    /// top of the screen is what pays for it.
    ///
    /// The rows go down a column and then down the next, never across, so that walking off the foot
    /// of one column arrives at the head of the following one - which is what up and down do, and
    /// there is nothing that walks sideways between them.
    ///
    /// It is answered as its lines and which of them, first and last, the marked row is on, for a
    /// window too short for all of them to be scrolled to it. The last row's go on to the end: the
    /// note is under it, and there is no row further down to walk to for the sake of reading it.
    let laid room at (screen: Screen) =
        let column =
            match screen.Rows |> List.map (fun row -> String.length row.Says) with
            | [] -> 0
            | widths -> List.max widths

        let named index (row: Row) =
            let mark = if at = Some index then Marker else "  "
            let digit = row.Digit |> Option.map string |> Option.defaultValue " "
            sprintf "  %s %s  %s  " mark digit (row.Says.PadRight column)

        let row index (row: Row) =
            let name = named index row

            if room - name.Length < Beside then
                Scene.folded room ((name + row.Does).TrimEnd())
            else
                Scene.wrap (room - name.Length) row.Does
                |> List.mapi (fun at does -> ((if at = 0 then name else String.replicate name.Length " ") + does).TrimEnd())

        // What one row takes with nothing said beside it: two spaces, the mark, a space, the digit,
        // two more, and the name padded out.
        let wide = column + 7

        // The rows as they are drawn, a list of lines for each one down, and which of those the
        // marked one is on.
        let rows, down =
            match columns room screen wide with
            | 1 -> screen.Rows |> List.mapi row, at
            | across ->
                let deep = (List.length screen.Rows + across - 1) / across

                [ for down in 0 .. deep - 1 ->
                      [ for over in 0 .. across - 1 do
                            let index = over * deep + down

                            match List.tryItem index screen.Rows with
                            | Some here -> yield (named index here).TrimEnd().PadRight wide
                            | None -> () ]
                      |> String.concat (String.replicate Gutter " ")
                      |> fun line -> [ line.TrimEnd() ] ],
                at |> Option.map (fun at -> at % deep)

        let indented lines =
            match lines with
            | [] -> []
            | _ ->
                (lines
                 |> List.collect (fun line -> Scene.folded room (("  " + (line: string)).TrimEnd())))
                @ [ "" ]

        let head = [ ""; $"=== {screen.Title} ==="; "" ] @ indented screen.Prose
        let lines = head @ List.concat rows @ [ "" ] @ indented screen.Note

        let marked =
            match down with
            | Some down when down < List.length rows ->
                let first = List.length head + List.sumBy List.length (List.truncate down rows)

                if down = List.length rows - 1 then
                    Some(first, List.length lines - 1)
                else
                    Some(first, first + List.length rows[down] - 1)
            | _ -> None

        lines, marked

    let draw room at screen =
        laid room at screen |> fst |> String.concat Environment.NewLine

    /// A screen as it is steered: the outermost one, and what turning the page and sealing the turn
    /// send. Those two are facts about the whole board rather than about any one list on it, which
    /// is why they sit here and not on `Screen` - every menu has neither - and why the page turns and
    /// the turn seals from however deep somebody has walked.
    ///
    /// A board may instead show its own rows, each with its digit beside it, where they belong on
    /// the board - the actions on the thing the board is about - and say so with `Shown`. The table
    /// then lists nothing under it: the digits still pick, Enter asks to seal, and the way out of
    /// the screen is the line `Backs` says. A list one of those rows opens is drawn as a list.
    ///
    /// `Points` are the things on such a board somebody may point at. The steering letters move
    /// between them by where they are drawn, and moving sends the line that points at the one
    /// arrived at - a line the game reads as a change of what this console is looking at, so a point
    /// is never a move and never reaches the record.
    ///
    /// `Units` is the line the unit key sends, where a board has more than one thing to give orders
    /// to: the game reads it as a change of which one the board is about, the way it reads a point.
    [<NoComparison; NoEquality>]
    type Steered =
        { Screen: Screen
          Pages: (int -> string) option
          Seals: string option
          Shown: bool
          Points: Point list
          Units: string option }

    /// Something on a board to point at: where it is drawn, as a row and a column counted any way
    /// the board likes so long as further down is a larger row and further right a larger column;
    /// the line that points at it; and whether it is the one pointed at now.
    and Point =
        { At: int * int
          Line: string
          Here: bool }

    let steered screen =
        { Screen = screen
          Pages = None
          Seals = None
          Shown = false
          Points = []
          Units = None }

    /// The point a step takes you to from the one pointed at: up and down to the nearest row that
    /// way and the column nearest along it, left and right along the same row. From nowhere, any
    /// step goes to the first point there is.
    let pointed (rows: int) (columns: int) (points: Point list) =
        match points |> List.tryFind (fun point -> point.Here) with
        | None -> List.tryHead points
        | Some here ->
            let row, column = here.At

            let ahead (point: Point) =
                let down, across = point.At

                if rows <> 0 then
                    sign (down - row) = sign rows
                else
                    down = row && sign (across - column) = sign columns

            points
            |> List.filter ahead
            |> List.sortBy (fun point ->
                let down, across = point.At
                abs (down - row), abs (across - column))
            |> List.tryHead

    /// Whose the keyboard is. Held rather than worked out from whether anything has been typed, so
    /// that a line may begin with one of the steering letters, and so that the prompt can be open
    /// and empty, which is what backspacing a line back to nothing leaves.
    type Prompt =
        | Shut
        | Open of line: string

        /// Sealing was asked for and is asked about before it is sent: a sealed turn cannot be
        /// walked back the way a mark can.
        | Offering of seal: string

    [<NoComparison; NoEquality>]
    type Standing =
        { Stack: (Screen * int) list
          Board: Steered
          Prompt: Prompt }

    /// Where somebody is standing, as the way down to it: which row of the first screen, then which
    /// row of the screen that one opens, and so on.
    ///
    /// A place is kept this way rather than as the screens themselves because a game builds its
    /// screens afresh every time it is asked for them - the ones somebody walked down are stale by
    /// the moment they are wanted again. A path is walked down whatever was handed back this time,
    /// and stops early where the screens no longer go that deep.
    let rec private descend (screen: Screen) path =
        let here at = [ (screen, at) ]

        match path with
        | [] -> here 0
        | at :: below ->
            let at = if at >= 0 && at < List.length screen.Rows then at else 0

            match List.tryItem at screen.Rows, below with
            | Some row, (_ :: _) ->
                match row.Pick with
                | Opens under -> descend under below @ here at
                | Sends _
                | Types _ -> here at
            | Some _, [] -> here at
            | None, _ -> here 0

    let standing (board: Steered) path =
        { Stack = descend board.Screen path
          Board = board
          Prompt = Shut }

    let facing standing = List.head standing.Stack

    /// The way back to where somebody is, outermost first - what `standing` is handed to put them
    /// back there. Answering a line used to give back only the row of the *first* screen, so taking
    /// anything on a list two deep dropped whoever took it back out to the top of the first one:
    /// a list of things to tick was a list you were thrown off every time you ticked one.
    let path standing =
        standing.Stack |> List.rev |> List.map snd

    /// How far to scroll a board taller than the window. In pages rather than lines, because how
    /// many lines a page is depends on the window and the list under the board, and only the screen
    /// drawing them knows either.
    type Scroll =
        | Windowful of by: int
        | Head
        | Foot

    /// Scrolling is an answer of its own rather than a field on `Standing`, because it is what is
    /// on the window and not where somebody is: a standing is handed back to put somebody back on
    /// the next board, and the next board may be another page, to be read from its head.
    ///
    /// A line answered carries where to stand once it is answered, which is where the key that sent
    /// it left somebody: a digit takes its row without the mark having been walked onto it, and a
    /// row that leaves sends somebody back out to the board.
    [<NoComparison; NoEquality>]
    type Answer =
        | Steering of Standing
        | Scrolling of Standing * Scroll
        | Answered of line: string * standing: Standing

    type private Press =
        | Moved of by: int
        | Turned of by: int
        | Paged of by: int
        | Cycled
        | Scrolled of Scroll
        | Offered
        | Picked
        | Numbered of char
        | Prompting
        | Backed
        | Ignored

    /// What a key means while the prompt is shut.
    ///
    /// Only the letters in the keymap steer, and nothing else does - not the arrows, not Tab, not a
    /// letter the keymap does not hold. A letter that is not a steering one used to start a line,
    /// but which letters steer is now the player's to choose, so the same key would start a line at
    /// one keyboard and move the mark at another. The space bar is the one way into the prompt, and
    /// is the same at every keyboard. So are the page keys, Home and End, which scroll a board as two
    /// of the letters do: the keymap holds letters, and these are not.
    let private pressed keymap (key: ConsoleKeyInfo) =
        match key.Key with
        | ConsoleKey.Enter -> Picked
        | ConsoleKey.Backspace
        | ConsoleKey.Escape -> Backed
        | ConsoleKey.PageDown -> Scrolled(Windowful 1)
        | ConsoleKey.PageUp -> Scrolled(Windowful -1)
        | ConsoleKey.Home -> Scrolled Head
        | ConsoleKey.End -> Scrolled Foot

        // Matched as a key as well as a character, because a space arrives as both: a terminal
        // sends ' ' with it and some send nothing at all.
        | ConsoleKey.Spacebar -> Prompting
        | _ ->
            match key.KeyChar with
            | ' ' -> Prompting
            | digit when Char.IsDigit digit -> Numbered digit
            | letter ->
                match Keymap.keyOf letter keymap with
                | Some Up -> Moved -1
                | Some Down -> Moved 1
                | Some Left -> Turned -1
                | Some Right -> Turned 1
                | Some Previous -> Paged -1
                | Some Next -> Paged 1
                | Some Seal -> Offered
                | Some Above -> Scrolled(Windowful -1)
                | Some Below -> Scrolled(Windowful 1)
                | Some Unit -> Cycled
                | None -> Ignored

    /// What a key means while a line is being typed. **Every** printable key is a letter, the
    /// steering ones included - which is the whole point of there being a mode at all: `search` was
    /// once untypeable at a game about searching, because its first letter steered instead.
    let private typing line (key: ConsoleKeyInfo) standing =
        let opened line =
            Steering { standing with Prompt = Open line }

        let shut () =
            Steering { standing with Prompt = Shut }

        match key.Key with
        | ConsoleKey.Enter -> Answered(line, standing)

        // Escape leaves the prompt before it leaves the screen: somebody half-way through a line
        // who changed their mind wants the line gone, not the screen.
        | ConsoleKey.Escape -> shut ()
        | ConsoleKey.Backspace when line = "" -> shut ()
        | ConsoleKey.Backspace -> opened (line.Substring(0, line.Length - 1))
        | ConsoleKey.Spacebar -> opened (line + " ")

        // The page keys are no letter anybody types, so a board can be read to its foot without
        // giving up the line.
        | ConsoleKey.PageDown -> Scrolling(standing, Windowful 1)
        | ConsoleKey.PageUp -> Scrolling(standing, Windowful -1)
        | _ when Char.IsControl key.KeyChar -> Steering standing
        | _ -> opened (line + string key.KeyChar)

    let answer keymap (key: ConsoleKeyInfo) standing =
        let showing, at = facing standing
        let here () = List.tryItem at showing.Rows

        // Taking a row stands somebody on it, however it was taken: a digit takes its row without
        // the mark walking there, and the way back that remembered the mark where it was opened
        // whatever list the mark had been left on when the board came back.
        let taking index (row: Row) =
            let standing =
                { standing with
                    Stack = (showing, index) :: List.tail standing.Stack }

            match row.Pick with
            | Sends line when row.Leaves ->
                Answered(
                    line,
                    { standing with
                        Stack = [ List.last standing.Stack ] }
                )
            | Sends line -> Answered(line, standing)

            // A row that writes the beginning of a line and waits hands the keyboard over as well,
            // or the rest of what it asked for could not be typed.
            | Types text -> Steering { standing with Prompt = Open text }
            | Opens under ->
                Steering
                    { standing with
                        Stack = (under, 0) :: standing.Stack }

        // Backing out of the innermost screen; from the outermost there is nowhere to go, so it
        // answers with whatever line the screen said stands for leaving it, if any.
        let out () =
            match standing.Stack with
            | [ _ ] ->
                match showing.Backs with
                | Some line -> Answered(line, standing)
                | None -> Steering standing
            | _ :: behind -> Steering { standing with Stack = behind }
            | [] -> Steering standing

        match standing.Prompt with
        | Open line -> typing line key standing

        // Anything but the seal or Enter is a no, and is used up saying it: a key pressed to get
        // out of the question is not also a key that does something else.
        | Offering seal ->
            if key.Key = ConsoleKey.Enter || Keymap.keyOf key.KeyChar keymap = Some Seal then
                Answered(seal, standing)
            else
                Steering { standing with Prompt = Shut }
        | Shut ->
            // On a board that shows its own rows, the letters that walk a list point instead, and
            // Enter, with no marked row to take, asks to seal.
            let onShown = standing.Board.Shown && List.length standing.Stack = 1

            let pointing rows columns =
                match pointed rows columns standing.Board.Points with
                | Some point when not point.Here -> Answered(point.Line, standing)
                | _ -> Steering standing

            let offering () =
                match standing.Board.Seals with
                | Some seal -> Steering { standing with Prompt = Offering seal }
                | None -> Steering standing

            match pressed keymap key with
            | Ignored -> Steering standing
            | Prompting -> Steering { standing with Prompt = Open "" }
            | Backed -> out ()
            | Scrolled scroll -> Scrolling(standing, scroll)
            | Moved by when onShown -> pointing by 0
            | Turned by when onShown -> pointing 0 by
            | Picked when onShown -> offering ()
            | Moved by ->
                Steering
                    { standing with
                        Stack = (showing, moved by at showing) :: List.tail standing.Stack }
            | Numbered digit ->
                match byDigit digit showing with
                | Some index -> taking index showing.Rows[index]
                | None -> Steering standing
            | Picked ->
                match here () with
                | Some row -> taking at row
                | None -> Steering standing
            | Paged by ->
                match standing.Board.Pages with
                | Some turn -> Answered(turn by, standing)
                | None -> Steering standing
            | Offered -> offering ()
            | Cycled ->
                match standing.Board.Units with
                | Some line -> Answered(line, standing)
                | None -> Steering standing

            // Turning on a row that has nothing to turn through takes it, and turning back backs
            // out, so a screen of plain rows can be walked into and out of with one hand.
            | Turned by ->
                match
                    here ()
                    |> Option.bind (fun row -> row.Turns |> Option.map (fun turn -> row, turn))
                with
                | Some(_, turn) -> Answered(turn by, standing)
                | None when by > 0 ->
                    match here () with
                    | Some row -> taking at row
                    | None -> Steering standing
                | None -> out ()

    /// What the keys do, as many to a line as fit `room`, and never one broken across two.
    let private hinting room hints =
        hints
        |> List.fold
            (fun lines (hint: string) ->
                match lines with
                | (line: string) :: above when line.Length + 3 + hint.Length <= room -> $"{line}   {hint}" :: above
                | _ -> $"  {hint}" :: lines)
            []
        |> List.rev

    /// The lines under the list: what the keys do here, then the line a line is typed on. The last
    /// is always the typed one, and is the only one that must never be painted - what somebody types
    /// is not markup.
    ///
    /// The hint is built from the keymap and names only what does something on this screen, so it
    /// is right for whoever moved which letters, and it is the one place the program names a key: a
    /// note that said "left and right" would be wrong for every player who moved them.
    ///
    /// `cut` is whether the board above was cut to the window, which only the screen drawing it
    /// knows. The keys that scroll it are named only then: on a board that fits they do nothing.
    ///
    /// `room` is how wide it may be drawn. The hint folds to it, and a line being typed that is
    /// longer shows its end, which is where it is being typed.
    let prompt room keymap cut standing =
        let showing, _ = facing standing
        let letter key = string (Keymap.letter key keymap)

        let pair first second does =
            $"{letter first} {letter second} {does}"

        match standing.Prompt with
        | Open line ->
            [ if cut then
                  yield! hinting room [ "PageUp PageDown scroll"; "Esc leaves the line" ]

              if line.Length + 3 > room then $"> ...{line.Substring(line.Length + 6 - room)}_" else $"> {line}_" ]
        | Offering _ ->
            Scene.folded room $"  Ready? {letter Seal} or Enter seals it, anything else does not."
            @ [ "> " ]
        | Shut when standing.Board.Shown && List.length standing.Stack = 1 ->
            let digits = showing.Rows |> List.choose (fun row -> row.Digit) |> List.map string

            let hint =
                [ if not (List.isEmpty standing.Board.Points) then
                      $"{letter Up}{letter Left}{letter Down}{letter Right} point"
                  match digits with
                  | [] -> ()
                  | [ one ] -> $"{one} does it"
                  | many -> $"{List.head many}-{List.last many} do"
                  if standing.Board.Seals.IsSome then "Enter ready"
                  if standing.Board.Units.IsSome then $"{letter Unit} unit"
                  match showing.Backs with
                  | Some line -> $"Esc {line}"
                  | None -> ()
                  if standing.Board.Pages.IsSome then pair Previous Next "page"
                  if cut then pair Above Below "scroll"
                  "space to type" ]

            hinting room hint @ [ "> " ]
        | Shut ->
            let hint =
                [ pair Up Down "move"
                  if showing.Rows |> List.exists (fun row -> row.Turns.IsSome) then
                      pair Left Right "turn"
                  if standing.Board.Pages.IsSome then pair Previous Next "page"
                  if standing.Board.Seals.IsSome then $"{letter Seal} ready"
                  if standing.Board.Units.IsSome then $"{letter Unit} unit"
                  if cut then pair Above Below "scroll"
                  "space to type" ]

            hinting room hint @ [ "> " ]
