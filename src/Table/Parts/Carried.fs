namespace Prototyping.Table

open System.Text.Json

/// What a player may steer by, as text: how a console at another machine is sent the rows its board
/// has, so that the keys do there what they would do here. A `Keys.Steered` holds functions, which
/// do not go down a wire, but all they are ever asked is a step back or a step on - so both answers
/// are written out, and read back as a function that picks one.
///
/// Everything a row may go without is an option, and so must anything added here be: that is what a
/// console reads as missing when the table it is at is older than it is.
module Carried =

    type Row =
        { Digit: string option
          Says: string
          Does: string
          Sends: string option
          Types: string option
          Opens: Screen option
          Turns: Steps option
          Leaves: bool }

    and Screen =
        { Title: string
          Prose: string list
          Rows: Row list
          Note: string list
          Backs: string option }

    and Steps = { Back: string; On: string }

    type Point =
        { Down: int
          Across: int
          Line: string
          Here: bool }

    type Board =
        { Screen: Screen
          Pages: Steps option
          Seals: string option
          Shown: bool
          Points: Point list
          Units: string option }

    let private stepped (step: int -> string) = { Back = step -1; On = step 1 }

    let private stepping steps by = if by < 0 then steps.Back else steps.On

    let rec private flat (screen: Keys.Screen) : Screen =
        { Title = screen.Title
          Prose = screen.Prose
          Note = screen.Note
          Backs = screen.Backs
          Rows =
            screen.Rows
            |> List.map (fun row ->
                { Digit = row.Digit |> Option.map string
                  Says = row.Says
                  Does = row.Does
                  Sends =
                    match row.Pick with
                    | Keys.Sends line -> Some line
                    | Keys.Types _
                    | Keys.Opens _ -> None
                  Types =
                    match row.Pick with
                    | Keys.Types text -> Some text
                    | Keys.Sends _
                    | Keys.Opens _ -> None
                  Opens =
                    match row.Pick with
                    | Keys.Opens under -> Some(flat under)
                    | Keys.Sends _
                    | Keys.Types _ -> None
                  Turns = row.Turns |> Option.map stepped
                  Leaves = row.Leaves }) }

    let rec private standing (screen: Screen) : Keys.Screen =
        { Title = screen.Title
          Prose = screen.Prose
          Note = screen.Note
          Backs = screen.Backs
          Rows =
            screen.Rows
            |> List.map (fun row ->
                { Digit = row.Digit |> Option.bind Seq.tryHead
                  Says = row.Says
                  Does = row.Does
                  Pick =
                    match row.Opens, row.Types with
                    | Some under, _ -> Keys.Opens(standing under)
                    | None, Some text -> Keys.Types text
                    | None, None -> Keys.Sends(row.Sends |> Option.defaultValue "")
                  Turns = row.Turns |> Option.map stepping
                  Leaves = row.Leaves }) }

    let write (board: Keys.Steered) =
        JsonSerializer.Serialize
            { Screen = flat board.Screen
              Pages = board.Pages |> Option.map stepped
              Seals = board.Seals
              Shown = board.Shown
              Points =
                board.Points
                |> List.map (fun point ->
                    { Down = fst point.At
                      Across = snd point.At
                      Line = point.Line
                      Here = point.Here })
              Units = board.Units }

    /// The board back again, or nothing for text that is not one, which is a board with no rows to
    /// a console and never a reason for it to stop.
    let read (text: string) : Keys.Steered option =
        try
            match JsonSerializer.Deserialize<Board> text |> box with
            | :? Board as board ->
                Some
                    { Screen = standing board.Screen
                      Pages = board.Pages |> Option.map stepping
                      Seals = board.Seals
                      Shown = board.Shown
                      Points =
                        board.Points
                        |> List.map (fun point ->
                            { At = point.Down, point.Across
                              Line = point.Line
                              Here = point.Here })
                      Units = board.Units }
            | _ -> None
        with _ ->
            None
