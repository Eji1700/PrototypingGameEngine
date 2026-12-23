namespace Prototyping.Table

open Prototyping.Engine

type Shown =
    | AtATerminal
    | InABrowser

[<NoComparison; NoEquality>]
type View<'Move, 'State, 'Notice> =
    {
        Name: string
        Describe: string

        Shown: Shown

        Palette: Palette

        Board: Margins -> PlayerId -> Model<'Move, 'State, 'Notice> -> string

        History: PlayerId -> Model<'Move, 'State, 'Notice> -> string

        Answer: PlayerId -> string -> Model<'Move, 'State, 'Notice> -> string

        Rules: string

        Says: string -> string

        Waiting: Waiting list -> string

        /// The same view drawn for a window that many columns across, for one read at another machine:
        /// the window it is drawn in has nothing to say about that one. `None` for a view that is as
        /// wide as it is, or that a reader fits for itself, as a page does.
        Within: (int -> View<'Move, 'State, 'Notice>) option
    }

module View =

    /// The view as a window `across` columns wide reads it, or as it stands where nobody has said
    /// how wide theirs is.
    let within across view =
        match across, view.Within with
        | Some across, Some within -> within across
        | _ -> view
