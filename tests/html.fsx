#load "Whole.fsx"
#load "Conforms.fsx"

open System
open System.Text.RegularExpressions
open Prototyping.Engine
open Prototyping.Table
open Prototyping.Turncoats
open Checks
open Whole

let private dealt = Playing.start 3 42UL |> Result.toOption |> Option.get

let private beholder = (Game.active (Playing.game dealt)).Id

let private owing = dealt |> Playing.update (Make Negotiate)

let private page = Page.page playing.Page standard

let private view = asPage

let private pageIn palette = Page.page playing.Page palette

let private viewIn palette =
    Playable.plainest InABrowser palette playing

let private screens =
    [ "board", Page.Screen, view.Board Margins.all beholder dealt
      "board, mid-negotiation", Page.Screen, view.Board Margins.all (Game.active (Playing.game owing)).Id owing
      "board with the notes off", Page.Screen, view.Board Margins.none beholder dealt
      "waiting",
      Page.Screen,
      view.Waiting
          [ { Player = beholder
              Expected = false
              Away = false
              Yours = true } ]
      "a line the game said", Page.Told, view.Says "It is Player 2's turn."
      "the record", Page.Told, view.History beholder dealt
      "the working behind a ruling", Page.Told, view.Answer beholder $"rule {Words.number (List.head Board.regions).Id}" dealt
      "the rules", Page.Told, view.Rules ]


// The two of these the contract never reaches - a table waiting on a stone, and an answer with a
// ruling's working in it - held as every fragment is. The rest are held for every game in `Conforms`.
Conforms.patched (
    screens
    |> List.filter (fun (name, _, _) -> name = "board, mid-negotiation" || name = "the working behind a ruling")
)

report "the page has a place for a board" true (page.Contains $"id=\"{Page.Screen}\"")

report "and a place for what the game says without one" true (page.Contains $"id=\"{Page.Told}\"")

report "and carries the client rather than sending anybody off to fetch it" true (page.Contains Page.Client)


report
    "the carried client's own vocabulary can be read out of it"
    true
    (Set.count Conforms.vocabulary > 8
     && Conforms.vocabulary.Contains "on"
     && Conforms.vocabulary.Contains "preserve-attr")

let private markups = page :: (screens |> List.map (fun (_, _, markup) -> markup))

report
    "the page and its screens do carry client attributes at all"
    true
    (markups
     |> List.sumBy (fun markup -> Regex.Matches(markup, @"\sdata-[a-zA-Z:._-]+=").Count) > 3)

report "and every one of them is one the carried client knows" [] (markups |> List.collect Conforms.strange |> List.distinct)


let private lines =
    screens |> List.collect (fun (_, _, markup) -> Conforms.posted markup)

report "the board has controls on it at all" true (List.length lines > 20)


report
    "a table waiting on a stone offers the move that hands one back"
    true
    (Conforms.posted (view.Board Margins.all (Game.active (Playing.game owing)).Id owing)
     |> List.exists (fun line -> line.StartsWith "return "))


let private onTheMap =
    Board.layout |> List.collect (List.map fst) |> List.map Board.region

let private short colour =
    (Words.glyph colour |> string).ToLowerInvariant()

let private allowed =
    [ for region in onTheMap do
          if region.Kind <> Dead then
              let here = Game.stones region.Id (Playing.game dealt)

              for colour in StoneColour.all do
                  if Pile.count colour here > 0 then
                      yield $"battle {short colour} {Words.number region.Id}"

                      for other in Board.neighbours region.Id do
                          if (Board.region other).Kind <> Dead then
                              yield $"march {short colour} {Words.number region.Id} {Words.number other}" ]

let private offered =
    Conforms.posted (view.Board Margins.all beholder dealt)
    |> List.filter (fun line -> line.StartsWith "battle " || line.StartsWith "march ")

report "the board does offer battles and marches at all" true (List.length allowed > 20)

report
    "and exactly the ones the position allows: one per colour standing there, to each region it borders"
    (List.sort allowed)
    (List.sort offered)


report
    "no march is offered between two regions that do not border each other"
    []
    (offered
     |> List.filter (fun line -> line.StartsWith "march ")
     |> List.filter (fun line ->
         match Commands.words line with
         | [ _; _; from; into ] ->
             match Board.tryId (int from), Board.tryId (int into) with
             | Some from, Some into -> not (Board.areAdjacent from into)
             | _ -> true
         | _ -> true))


let private bare =
    onTheMap
    |> List.filter (fun region -> Pile.isEmpty (Game.stones region.Id (Playing.game dealt)))

report "there is a region with nothing standing on it" true (not (List.isEmpty bare))

report
    "and it offers nothing to do with what is not there"
    []
    (bare
     |> List.collect (fun region -> offered |> List.filter (fun line -> line.EndsWith $" {Words.number region.Id}")))

let private redIsTeal =
    Palette.set "red" "teal" standard |> Result.toOption |> Option.get

report
    "the page is drawn in the palette it is given"
    true
    (pageIn redIsTeal |> mentions (Palette.paint (Palette.shadeOf "red" redIsTeal)))

report "and not in the one it was not" false (pageIn redIsTeal |> mentions (Palette.paint (Palette.shadeOf "red" standard)))

report
    "the board itself is the same board whatever the colours"
    (view.Board Margins.all beholder dealt)
    ((viewIn redIsTeal).Board Margins.all beholder dealt)

report
    "the colours are offered as the same words a console types for them"
    true
    (pageIn redIsTeal |> mentions "value=\"red=teal\"")


let private knocked = Page.Nudge.TrimEnd('(', ')')

report "what the stream knocks on is a name the page defines" true (page |> mentions $"window.{knocked}=")


report "the page carries the button that asks the browser's permission" true (page |> mentions $"id=\"{Page.Notify}\"")

report "and the page's own script goes looking for it by that name" true (page |> mentions $"getElementById('{Page.Notify}')")


// A cell that is pressed, as a map's hex is, keeps the colour its name is in at a terminal.
let private pressed =
    Readers.Pages.screen (Patch("a1", Tone.Slot "hill", [ Does("a1 hl", "where a1", Tone.Slot "hill") ]))

report "a line to press is drawn in its own colour" true (pressed |> mentions "style=\"color: var(--hill)\">a1 hl</button>")

report "and still sends its line" true (pressed |> mentions "where%20a1")


// A map with a hole in a row: the blank keeps its place, so the cell after it stays in its column.
let private holed =
    Readers.Pages.screen (
        Walled(
            3,
            [ { Shift = 0
                Cells =
                  [ Patch("a1", Tone.Quiet, [ Scene.says "a1" ])
                    Blank
                    Patch("a3", Tone.Quiet, [ Scene.says "a3" ]) ] } ]
        )
    )

report
    "a blank cell in a grid is a hidden tile in its place, not nothing"
    [ "a1"; "hole"; "a3" ]
    (Regex.Matches(holed, "tile hole|>a\\d<")
     |> Seq.map (fun found -> found.Value.Trim('>', '<').Replace("tile ", ""))
     |> List.ofSeq)

report "and the page's stylesheet hides it" true (page |> mentions ".grid .hole { visibility: hidden; }")

finish ()
