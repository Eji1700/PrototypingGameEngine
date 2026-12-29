namespace Prototyping.Table

open Prototyping.Engine

type Curtain =
    | Hanging
    | Lifted

/// How much of a screen to draw, which of a game's own screens, and how far through a beat it is
/// being drawn. None of it is part of the game - the switches and the name are boxes round the
/// game itself - so none reaches the model or the record, and at a table over a network each
/// person has their own.
///
/// `Phase` is the one thing here that is not a player's choice: it runs from 0 at a beat towards 1
/// just before the next, and is how a board drawn between two beats knows how far a moving piece
/// has got. A game with no frame clock is only ever drawn at 0.
type Margins =
    {
        Notes: bool
        Commands: bool

        // `Logged` rather than `Log`: a `Model` has a `Log`, and F# resolves a field on an
        // un-annotated value by name alone, so the clash would silently retype `model.Log`.
        Logged: bool

        /// Which of its own screens a game is drawing for this console, by whatever name the game
        /// calls it. Empty means "whatever you show by default", which is every game with only one.
        ///
        /// The table neither knows nor asks what the word means. It carries it the way it carries the
        /// three switches above - per console, and never into the model or the record - so a game
        /// with several screens keeps them apart at a shared keyboard, over a socket and in a browser
        /// without holding any state of its own.
        Showing: string

        Phase: float

        /// Whether a game hides from the seat it draws for what that seat was never shown. It hangs
        /// wherever a game is played. Only a review looking as everyone lifts it, so no line typed at
        /// a table can, and a record never carries it. A game with nothing to hide may ignore it and
        /// draw the board it always draws.
        Curtain: Curtain
    }

module Margins =

    let all =
        { Notes = true
          Commands = true
          Logged = true
          Showing = ""
          Phase = 0.0
          Curtain = Hanging }

    let none =
        { Notes = false
          Commands = false
          Logged = false
          Showing = ""
          Phase = 0.0
          Curtain = Hanging }

    let through phase margins = { margins with Phase = phase }

    /// What this console is looking at, or the game's own default where it has not said.
    let showing fallback margins =
        if margins.Showing = "" then fallback else margins.Showing

    /// Which of `count` frames a phase falls in - what a terminal picking one of a few pictures
    /// wants, rather than the fraction itself.
    let frame count margins =
        if count <= 1 then 0 else margins.Phase * float count |> int |> max 0 |> min (count - 1)

[<RequireQualifiedAccess>]
type Tone =
    | Plainly
    | Quiet
    | Yours
    | Slot of key: string

type Span = { Text: string; Tone: Tone }

type Line = Span list

/// One row of a `Walled` grid, set in by `Shift` halves of a cell. A `Blank` among its cells is a
/// hole: every reader keeps its place and draws nothing in it, so a map need not be a rectangle.
type Course = { Shift: int; Cells: Scene list }

and Scene =
    | Blank

    | Heading of string

    | Say of Line

    | Note of string

    | Written of string

    | Block of title: string * Scene list

    | Stack of Scene list

    | Beside of Scene list

    | Aligned of Line list list

    | Walled of across: int * Course list

    | Tile of title: string option * tone: Tone * body: Scene list

    | Patch of shape: string * tone: Tone * body: Scene list

    | Big of Span

    | Does of caption: string * line: string * tone: Tone

    // A board of many small cells rather than a few big ones. `Walled` walls every cell, which is
    // right for nine squares and unreadable at two hundred and fifty-six; a field is a glyph a
    // cell, in rows with a label down the side and a legend across the top.
    | Field of legend: string * rows: (string * Speck list) list

/// One cell of a field. `Mood` is what the cell is *doing* rather than what it is - turning,
/// landing, lit - as bare words: a page turns them into classes it animates from the game's own
/// stylesheet, and a terminal, which cannot be part-way through anything, ignores them.
and Speck =
    { Glyph: string
      Tone: Tone
      Mood: string list }

module Span =

    let plainly text = { Text = text; Tone = Tone.Plainly }

    let quiet text = { Text = text; Tone = Tone.Quiet }

    let yours text = { Text = text; Tone = Tone.Yours }

    let slot key text = { Text = text; Tone = Tone.Slot key }

    let toned tone text = { Text = text; Tone = tone }

module Speck =

    let quiet glyph =
        { Glyph = glyph
          Tone = Tone.Quiet
          Mood = [] }

    let toned tone glyph =
        { Glyph = glyph
          Tone = tone
          Mood = [] }

    let slot key glyph = toned (Tone.Slot key) glyph

    let doing mood speck = { speck with Mood = speck.Mood @ mood }

module Scene =

    let says text = Say [ Span.plainly text ]

    let quietly text = Say [ Span.quiet text ]

    let noted (margins: Margins) text =
        if margins.Notes then Note text else Blank

    let private boxed on title body =
        if on then Block(title, body) else Blank

    let offering (margins: Margins) title body = boxed margins.Commands title body

    let listing (margins: Margins) title text = offering margins title [ Written text ]

    /// What the game has been saying, if the reader still wants to see it - a dozen lines of what
    /// led to a board, under the board somebody is trying to read, is a dozen lines in the way.
    let logged (margins: Margins) title body = boxed margins.Logged title body

    [<Literal>]
    let Lately = 3

    /// The last few of the game's lines, once the reader has put the notes and the commands away:
    /// a board with both boxes gone is a board somebody is playing rather than reading about, and
    /// twelve lines under it are twelve lines it has to share the window with.
    let lately (margins: Margins) lines =
        if margins.Notes || margins.Commands then
            lines
        else
            lines |> List.skip (max 0 (List.length lines - Lately))

    /// A control that types exactly what it says, for a word that is its own caption.
    let types line = Does(line, line, Tone.Plainly)

    /// The reader's own seat, marked as such after its name. The mark is the table's word, so no
    /// game writes it for itself.
    let seated name yours seat =
        name seat + (if yours then " (you)" else "")

    let plainText (line: Line) =
        line |> List.map (fun span -> span.Text) |> String.concat ""

    let cell tone text : Line = [ Span.toned tone text ]

    let squared cells = { Shift = 0; Cells = cells }

    let private wrapping measured room (text: string) =
        let put (lines, line) word =
            if line = "" then lines, word
            elif measured line + 1 + measured word <= room then lines, line + " " + word
            else lines @ [ line ], word

        let lines, last = text.Split ' ' |> Array.fold put ([], "")
        lines @ [ last ]

    let wrap room text = wrapping String.length room text

    let paragraph room text = wrap room text |> String.concat "\n"

    /// A word as it is, or in as many pieces as it takes to fit a width. Each is the longest there is
    /// room for, so a colour that begins or ends at the edge is kept whole with the piece before it.
    let rec private broken measured room (word: string) =
        if measured word <= room then
            [ word ]
        else
            let fits =
                [ 1 .. word.Length ]
                |> List.findBack (fun length -> length = 1 || measured (word.Substring(0, length)) <= room)

            word.Substring(0, fits) :: broken measured room (word.Substring fits)

    /// A line as it is, or as the lines it takes to fit a width, each set in as far as it was. A
    /// word longer than the width is broken at it: left whole, the edge of a box runs past the window,
    /// and the terminal takes a line for the rest of it that nothing counted and nothing draws over.
    /// `measured` is how wide a piece of it comes to, for a line with colours in it.
    let foldedBy measured room (line: string) =
        if measured line <= room then
            [ line ]
        else
            let words = line.TrimStart ' '
            let inset = min (line.Length - words.Length) (room / 2)

            // Every piece but the last of a word is as wide as there is room for, so wrapping never puts
            // two of them back together with a space.
            words.Split ' '
            |> Seq.collect (broken measured (room - inset))
            |> String.concat " "
            |> wrapping measured (room - inset)
            |> List.map (fun piece -> String.replicate inset " " + piece)

    let folded room line = foldedBy String.length room line

    [<Literal>]
    let Prose = 66

    /// A paragraph at the width prose is comfortable at, which is narrower than a board.
    let prose text = paragraph Prose text


    let runs (glyphs: (string * Tone) seq) : Line =
        glyphs
        |> Seq.fold
            (fun spans (glyph, tone) ->
                match spans with
                | (span: Span) :: rest when span.Tone = tone -> { span with Text = span.Text + glyph } :: rest
                | _ -> { Text = glyph; Tone = tone } :: spans)
            []
        |> List.rev


    [<Literal>]
    let NothingYet = "nothing yet"

    let log told (model: Model<'Move, 'State, 'Notice>) =
        match model.Log with
        | [] -> [ quietly NothingYet ]
        | notices -> notices |> List.rev |> List.map (told >> says)

    let record footer rows =
        match rows with
        | [] -> Block("The record", [ quietly NothingYet ])
        | rows -> Block("The record", [ Aligned rows; quietly footer ])

    let rules help = Block("The rules", [ Written help ])

    let verbs (listed: (string * string) list) =
        let across = listed |> List.map (fst >> String.length) |> List.fold max 0

        listed
        |> List.map (fun (verb: string, says) -> "  " + verb.PadRight across + "  " + says)
        |> String.concat "\n"


    module Filling =
        let title = "Waiting for the table to fill"

        let standing (seat: Waiting) =
            if seat.Expected then "still to arrive"
            elif seat.Away then "here, but their console has gone"
            else "here"

        let stillToCome (seats: Waiting list) =
            match seats |> List.filter (fun seat -> seat.Expected) |> List.length with
            | 0 -> "Everybody is here."
            | more -> $"{more} more to come. The game begins once every seat is taken."

    let waiting name (seats: Waiting list) =
        let standing (seat: Waiting) =
            [ (if seat.Yours then Span.yours else Span.plainly) (seated name seat.Yours seat.Player) ]
            :: [ [ Span.quiet (Filling.standing seat) ] ]

        Stack
            [ Heading Filling.title
              Block("The table", [ Aligned(seats |> List.map standing); quietly (Filling.stillToCome seats) ]) ]
