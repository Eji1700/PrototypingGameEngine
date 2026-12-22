namespace Prototyping.Table

open System.IO
open System.Text.RegularExpressions
open Spectre.Console
open Spectre.Console.Rendering

[<NoComparison; NoEquality>]
type Marking =
    { Patterns: string list
      Paint: Palette -> Match -> string }

module Tint =

    /// What a heading is drawn in, wherever one is drawn: the ones found in plain text, and the
    /// rules and panel titles a rich screen draws for itself.
    [<Literal>]
    let HeadingInk = "bold"

    let wrap style (text: string) = $"[{style}]{text}[/]"

    let yours palette = Palette.ink (Palette.own palette)

    let private ours =
        [ @"(?<tableHeading>^={3}.*?={3}(?=\r?$))"
          @"(?<tableBlock>^[A-Z][A-Z ]*[A-Z](?=\r?$))"
          @"(?<tableYou>\(you\))"
          @"(?<tableActive>->)" ]

    /// A game's own patterns and the ones every board shares, compiled into one alternation of
    /// named groups - so the text is walked once and the first pattern to match a piece of it wins.
    /// The text is escaped before the rules run, so a board that draws a '[' does not become markup.
    let markup (marking: Marking) =
        let rules =
            Regex(String.concat "|" (ours @ marking.Patterns), RegexOptions.Multiline ||| RegexOptions.Compiled)

        let mark palette (found: Match) =
            let matched (name: string) = found.Groups[name].Success

            if matched "tableHeading" || matched "tableBlock" then wrap HeadingInk found.Value
            elif matched "tableYou" || matched "tableActive" then wrap (yours palette) found.Value
            else marking.Paint palette found

        fun palette (text: string) -> rules.Replace(Markup.Escape text, mark palette)

    let private drawing width (writer: StringWriter) =
        let console =
            AnsiConsole.Create(
                AnsiConsoleSettings(
                    Ansi = AnsiSupport.Yes,
                    ColorSystem = ColorSystemSupport.EightBit,
                    Out = AnsiConsoleOutput(writer)
                )
            )

        console.Profile.Width <- width
        console

    let renderAt width (what: IRenderable) =
        use writer = new StringWriter()
        (drawing width writer).Write what
        writer.ToString()

    /// How wide something comes to where nothing squeezes it, up to `room`.
    let widest room (what: IRenderable) =
        use writer = new StringWriter()
        let console = drawing room writer
        what.Measure(RenderOptions.Create(console, console.Profile.Capabilities), room).Max

    // Rendered far wider than any terminal, because this is painting a line of text rather than
    // laying out a screen: Spectre would otherwise wrap it to a width nothing here has asked for.
    // Markup Spectre cannot parse comes back as the text was rather than taking the screen down:
    // the text is escaped before the patterns run, so the only markup here is what a game's own
    // `Paint` wrote, and a bracket out of place in that should cost the colour and no more.
    let painter marking =
        let markup = markup marking

        fun palette (text: string) ->
            try
                renderAt 1000 (Markup(markup palette text))
            with _ ->
                text
