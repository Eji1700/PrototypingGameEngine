namespace Prototyping.Table

/// What a table can be heard doing, named for what happened rather than for what it sounds like -
/// the same bargain a `Tone` makes about colour, so a table is free to make them however it can.
///
/// The first three are a scale of how much has happened: a `Tap` is small and comes constantly, a
/// `Chime` came out well, a `Fanfare` came out well and rarely. The last two are off that scale -
/// `Ready` is the table waiting on somebody again, `Knell` something ended or stopped short.
type Sound =
    | Tap
    | Chime
    | Fanfare
    | Ready
    | Knell

module Sound =

    /// Whether a table with one bell should ring for it - a judgement about how *often* a sound
    /// comes rather than how much it is worth. A page tells five sounds apart and makes all five;
    /// a terminal has one bell and keeps it for the three that come rarely enough to be worth
    /// interrupting somebody with, because a bell twice a second is a noise rather than a sound.
    let worthABell =
        function
        | Tap
        | Chime -> false
        | Fanfare
        | Ready
        | Knell -> true

    let all = [ Tap; Chime; Fanfare; Ready; Knell ]

    let word =
        function
        | Tap -> "tap"
        | Chime -> "chime"
        | Fanfare -> "fanfare"
        | Ready -> "ready"
        | Knell -> "knell"

    let byWord said =
        all |> List.tryFind (fun sound -> word sound = said)


/// Qualified, because three of these are words the table uses elsewhere: a `Told` is also what the
/// engine calls a notice, a `Screen` is also a menu, and a `Seated` is also a machine at a seat.
///
/// `Heeded` goes to the console whose line moved the game, however it was sent. What the table had
/// told it was the answer to an earlier line, and a page that keeps that beside the new board shows
/// a card about a game that has since moved on. A terminal has scrolled it away already.
///
/// `Steered` is a `Screen` to a console that has said how wide its window is, which is one that can
/// walk rows: the board, and under it what `Carried` makes of the rows, or nothing for a board that
/// has none.
[<RequireQualifiedAccess>]
type ToPlayer =
    | Seated of seat: int * token: string
    | Screen of text: string
    | Steered of text: string * rows: string
    | Told of text: string
    | TurnedAway of why: string
    | GotUp of said: string
    | Nudged
    | Rang of Sound
    | Heeded

type Post = { To: string; Say: ToPlayer }
