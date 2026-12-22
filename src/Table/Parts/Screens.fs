namespace Prototyping.Table

open Prototyping.Common

/// What is on the terminal, so the same screen is not written over itself again. A value rather
/// than a line count because a count cannot answer "is this already there", and it lives beside
/// `cleared` because a terminal just wiped has nothing on it to be identical to.
[<NoComparison>]
type Drawn =
    {
        Lines: int
        Text: string

        /// The window the text was drawn into. A window made another size since has the text
        /// somewhere else on it, and drawing over it there leaves the old one showing through.
        Across: int
        Down: int
    }

module Screens =

    let nothing =
        { Lines = 0
          Text = ""
          Across = 0
          Down = 0 }

    let steering () = not System.Console.IsInputRedirected

    // The letters that steer, as this keyboard has them. Kept here rather than handed to every
    // `asking`, because they belong to the keyboard and not to any one screen - and the keyboard page
    // changes them while it is being steered by them.
    let mutable private letters = Keymap.standard

    let lettered keymap = letters <- keymap

    let lettering () = letters

    let cleared () =
        try
            System.Console.Clear()
        with _ ->
            ()

    let private wasCalled =
        lazy
            (try
                match System.Console.Title with
                | "" -> "Proto"
                | title -> title
             with _ ->
                 "Proto")

    let marking wanted =
        try
            System.Console.Title <- if wanted then $"* {wasCalled.Value}" else wasCalled.Value
        with _ ->
            ()

    let held () =
        if steering () then
            printf "Press any key."
            System.Console.ReadKey true |> ignore

    /// The narrowest a window is taken to be - a terminal mid-resize can answer nought, and twenty
    /// columns is the least a row's marker, digit and name can be laid out in - and what a
    /// redirected console is written to fit, having no window to ask about.
    [<Literal>]
    let private Narrowest = 20

    [<Literal>]
    let private Usual = 80

    let private across () =
        try
            max Narrowest (System.Console.WindowWidth - 1)
        with _ ->
            Usual

    // Whether what is drawn is read in this window. A table hosted for others is drawn here and
    // read in theirs, and this window has nothing to say about how wide those are.
    let mutable private ours = false

    let readHere here = ours <- here

    /// How wide to draw something that would be `wide`: no wider than this window, where this
    /// window is where it is read.
    let within wide =
        if ours && not System.Console.IsOutputRedirected then min wide (across ()) else wide

    let private escapes =
        System.Text.RegularExpressions.Regex("\027\[[0-9;]*m", System.Text.RegularExpressions.RegexOptions.Compiled)

    /// How many columns a line takes on the screen. The colours in it are letters in the string and
    /// nothing at all on the screen.
    let private seen (line: string) =
        if line.Contains '\027' then escapes.Replace(line, "").Length else line.Length

    /// Draw over what is already on the screen rather than clearing it first, which is what keeps a
    /// board redrawn several times a second from flickering. Every line is padded to the width and
    /// any line the last drawing used and this one does not is blanked, so nothing is left behind.
    /// A screen identical to the one already there is not written again. Answers with what is now
    /// on the terminal, to be passed back in next time - after `cleared`, that is `nothing`.
    let redrawn (before: Drawn) (text: string) =
        let width = across ()

        let room =
            try
                System.Console.WindowHeight
            with _ ->
                0

        // A window made another size since the last drawing has that drawing somewhere else on it,
        // wrapped or scrolled, so there is nothing to draw over; it is wiped and drawn afresh.
        let resized = before.Lines > 0 && (width <> before.Across || room <> before.Down)

        if before.Text = text && not resized then
            before
        else

        let lines = text.Replace("\r\n", "\n").Split '\n'

        if resized || (room > 0 && lines.Length >= room) then
            cleared ()
        else
            try
                System.Console.SetCursorPosition(0, 0)
            with _ ->
                ()

        let over = System.Text.StringBuilder()

        for line in lines do
            over.Append(line).AppendLine(String.replicate (max 0 (width - seen line)) " ")
            |> ignore

        if not resized then
            for _ in lines.Length .. before.Lines - 1 do
                over.AppendLine(System.String(' ', width)) |> ignore

        printf "%s" (over.ToString())

        { Lines = lines.Length
          Text = text
          Across = width
          Down = room }

    /// How long to wait between looks at the keyboard: short enough that a key is never felt to
    /// lag, long enough that a table waiting on its next beat is not spinning.
    [<Literal>]
    let private Glance = 8

    let awaiting (until: System.DateTime) =
        let rec waiting () =
            if System.Console.KeyAvailable then
                Some(System.Console.ReadKey true)
            elif System.DateTime.UtcNow >= until then
                None
            else
                System.Threading.Thread.Sleep Glance
                waiting ()

        waiting ()

    let private size () =
        try
            System.Console.WindowWidth, System.Console.WindowHeight
        with _ ->
            0, 0

    /// The next key, or nothing if the window stops being the size it `was` first.
    let rec private pressedIn was =
        if System.Console.KeyAvailable then
            Some(System.Console.ReadKey true)
        elif size () <> was then
            None
        else
            System.Threading.Thread.Sleep Glance
            pressedIn was

    /// The fewest lines a window is taken to have. A terminal that answers with fewer - or with
    /// none, mid-resize - is given eight, which is too few to cut a board to, so the board is drawn
    /// whole rather than cut to nothing.
    [<Literal>]
    let private Shortest = 8

    /// How many lines there are to draw into, or no limit at all where there is no window to ask
    /// about - which is every redirected console, and nothing reading one is looking at edges.
    let private room () =
        try
            max Shortest (System.Console.WindowHeight - 1)
        with _ ->
            System.Int32.MaxValue

    /// The fewest spare lines worth cutting a board to: one for the line that says it was cut, and
    /// two of the board itself.
    [<Literal>]
    let private Worth = 3

    /// Where a body of `length` lines is cut, if it is: how far it is scrolled once that is kept
    /// between its head and its foot, how far down its foot is, and how far a page goes. A page is
    /// the board seen between the two cut lines less two, so the last lines read are still there to
    /// read on from.
    let private reach room rest length scrolled =
        let spare = room - rest

        if length <= spare || spare < Worth then
            None
        else
            let deepest = length - (spare - 1)
            Some(min deepest (max 0 scrolled), deepest, max 1 (spare - 4))

    /// A body trimmed to what is left after everything that must be drawn, `scrolled` lines down.
    ///
    /// The rows, the note and the prompt are how somebody gets off a screen, so they are never what
    /// gets cut; a board is the part that is as long as it likes. What is cut says so, at whichever
    /// end it is cut, because a board that quietly stopped early would be a board somebody read the
    /// wrong answer off.
    let fitting room rest (says: string -> string) scrolled (body: string list) =
        match reach room rest (List.length body) scrolled with
        | None -> body
        | Some(scrolled, deepest, _) ->
            let above =
                if scrolled = 0 then [] else [ says $"""  ... {Counting.several "line" "lines" scrolled} above""" ]

            let below = scrolled < deepest
            let shown = room - rest - List.length above - (if below then 1 else 0)
            let kept = body |> List.skip scrolled |> List.truncate shown

            // At least two lines are cut below whenever any are: a foot one line out of sight is
            // in sight once the line saying so is not needed. So the count is never one.
            above
            @ kept
            @ [ if below then
                    says $"  ... {List.length body - scrolled - shown} more lines below" ]

    /// A screen to steer by its keys - unless input is coming from somewhere that has no keys to
    /// press, in which case the screen is printed once and a line is read.
    ///
    /// `above` is something already drawn - a board, in a view of its own choosing - and it is
    /// printed as it stands rather than handed to `says`. Painting a drawing that has already been
    /// painted throws it away: what a rich board is made of is escapes rather than markup, and the
    /// second pass eats them. A menu has nothing drawn for it and answers "". It is a function
    /// because it is drawn to the window, and is asked for again whenever the window is made another
    /// size.
    let askingOver (says: string -> string) said (above: unit -> string) (board: Keys.Steered) at =
        let lines (text: string) =
            text.Replace("\r\n", "\n").Split '\n' |> Array.toList

        // Folded here rather than left for the terminal to wrap, which would take lines nothing
        // counted.
        let folded text =
            lines text |> List.collect (Scene.foldedBy seen (across ()))

        // Answers with the frame, how far down the board it was drawn and how far a page goes, both
        // nought for a board that fits: only the frame knows the room, and the scroll is kept as
        // drawn so that a press past either end is not one more to press back.
        let frame above standing index scrolled =
            let showing, _ = Keys.facing standing

            let tail said cut =
                [ if not (board.Shown && List.length standing.Stack = 1) then
                      yield! lines (says (Keys.draw (across ()) index showing))

                  yield! said

                  // Whose the keyboard is, said where somebody is about to press a key. A mode with
                  // no sign of itself is a mode people press keys into and wonder at.
                  if steering () then
                      let shown = Keys.prompt (across ()) (lettering ()) cut standing
                      let hints, typed = List.splitAt (List.length shown - 1) shown

                      yield! List.map says hints
                      yield! typed
                  else
                      yield "> " ]

            let room = room ()

            // What was last said goes under the board, unless that leaves none of the board to go
            // under: then it is read where the board was, scrolled as a board is, until the next
            // line answered puts the board back.
            let body, tail =
                let said = if said = "" then [] else lines (says (String.concat "\n" (folded said)))

                if above <> "" && room - List.length (tail said false) < Worth then
                    said, tail []
                else
                    (if above = "" then [] else folded above), tail said

            let reaching tail =
                reach room (List.length tail) (List.length body) scrolled

            // Naming the scroll keys may take the hint a line more, which is a line less of the
            // board, so a board that is cut is measured again under the hint that says so.
            let tail, reached =
                let plain = tail false

                match reaching plain with
                | None -> plain, None
                | Some _ ->
                    let named = tail true
                    named, reaching named

            let text =
                String.concat System.Environment.NewLine (fitting room (List.length tail) says scrolled body @ tail)

            match reached with
            | Some(scrolled, _, page) -> text, scrolled, page
            | None -> text, 0, 0

        // The board, and the size of the window it was drawn to. The size is read first, so a window
        // that changes under the drawing is drawn again rather than missed.
        let sized () =
            let size = size ()
            size, above ()

        // The scroll is held here and nowhere else: whatever answers a line is drawn afresh, and may
        // be another page, so it is read from its head again.
        let rec steer drawn board standing scrolled =
            let was, above = board
            let _, index = Keys.facing standing
            let text, scrolled, page = frame above standing (Some index) scrolled

            // Drawn over rather than cleared and written again. Clearing first and then writing more
            // lines than the window holds is what made a tall screen arrive in pieces: the terminal
            // scrolled what had just been cleared, and the eye caught the halves.
            let drawn = redrawn drawn text

            match pressedIn was with
            // Wiped whatever `redrawn` would make of it: a window being dragged can change again
            // between the measuring and the drawing, and then what is on it is no size anybody knows.
            | None ->
                cleared ()
                steer nothing (sized ()) standing scrolled
            | Some key ->

            match Keys.answer (lettering ()) key standing with
            | Keys.Steering next -> steer drawn board next scrolled
            | Keys.Scrolling(next, Keys.Windowful by) -> steer drawn board next (scrolled + by * page)
            | Keys.Scrolling(next, Keys.Head) -> steer drawn board next 0
            | Keys.Scrolling(next, Keys.Foot) -> steer drawn board next System.Int32.MaxValue
            | Keys.Answered(line, standing) -> Some line, Keys.path standing

        if steering () then
            // Cleared once, and drawn over from then on. The first frame has whatever was on the
            // terminal before it under it; every frame after is written over the last.
            cleared ()
            steer nothing (sized ()) (Keys.standing board at) 0
        else
            let text, _, _ = frame (above ()) (Keys.standing board at) None 0
            printf "%s" text

            match System.Console.ReadLine() with
            | null -> None, at
            | line -> Some line, at

    /// The same, for a screen that is the whole of what is on the terminal - which is every menu.
    let asking says said screen at =
        askingOver says said (fun () -> "") (Keys.steered screen) at
