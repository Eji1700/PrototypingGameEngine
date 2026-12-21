namespace Prototyping.Table

open System
open System.Text.Json.Serialization
open Falco.Markup
open Falco.Datastar

type Shell =
    { Title: string
      Sheet: string
      Placeholder: string

      Keys: (string * string) list }

module Page =

    [<Literal>]
    let Screen = "screen"

    [<Literal>]
    let Told = "told"

    [<Literal>]
    let Client = "/datastar.js"

    [<Literal>]
    let Stream = "/stream"

    [<Literal>]
    let Say = "/say"

    [<Literal>]
    let Amiss = "/amiss"

    /// Where a house deals a table, for a form and nothing else: a link is a GET, and a GET is what
    /// a prefetch or a preview sends.
    [<Literal>]
    let Open = "/open"

    [<Literal>]
    let Notify = "notify"

    [<Literal>]
    let Nudge = "nudged()"

    [<Literal>]
    let Alive = "alive()"

    /// What the page is asked to do when the table makes a sound. A `Sound` is named for what
    /// happened rather than for what it sounds like, so this is where the one becomes the other;
    /// what each then sounds like is the five recipes in `sounding`.
    let rang sound = $"rang('{Sound.word sound}')"

    type Signals =
        { [<JsonPropertyName("line")>]
          Line: string }

    let nothingTyped = { Line = "" }

    let tightRows =
        """
.rows .row > span { padding-bottom: 0; line-height: 1.15; }
"""


    /// An attribute whose value is text of ours. `Attr.create` writes a value exactly as given, so
    /// a '"' or an '&' in one would end the attribute early or start an entity; this is load-bearing
    /// rather than tidy, since a slot's key from a game goes into a `style` attribute through it.
    let attr name (value: string) =
        Attr.create name (Net.WebUtility.HtmlEncode value)

    /// An attribute of the client's that stands for itself, given an empty value instead:
    /// `data-bind:line` and `data-bind:line=""` say the same thing to the client, and only the
    /// second is well-formed XML, which is what the checks read every screen as.
    let valued =
        function
        | NonValueAttr name -> KeyValueAttr(name, "")
        | given -> given

    let quiet text =
        Elem.span [ Attr.class' "quiet" ] [ Text.enc text ]

    let note text =
        Elem.p [ Attr.class' "note" ] [ Text.enc text ]

    let block title content =
        Elem.section [ Attr.class' "block" ] (Elem.h2 [] [ Text.enc title ] :: content)

    let lines (text: string) = Elem.pre [] [ Text.enc text ]

    let private posting (line: string) =
        Ds.onClick (Ds.post $"{Say}?line={Uri.EscapeDataString line}")

    /// A button that sends `line`, carrying whatever else it is given as well: a scene's colour.
    let typesWith extra line caption =
        Elem.button ([ Attr.class' "types"; attr "title" line; posting line ] @ extra) [ Text.enc caption ]

    let types line caption = typesWith [] line caption


    let screen content =
        renderNode (Elem.main [ Attr.id Screen ] content)

    let aside content =
        renderNode (Elem.aside [ Attr.id Told ] content)

    let says (text: string) =
        aside [ Elem.div [ Attr.class' "said" ] [ Text.enc text ] ]


    // --- the rows a game steers by, drawn to be tapped -------------------------------------------
    //
    // The same `Keys.Steered` a terminal walks with its letters, drawn as things to press, so that a
    // phone can play without a keyboard. Every control sends a line the game already reads through
    // the same `/say` a typed line goes by, so a game played by taps writes the record one played by
    // hand would. The digits are left off: they are keys, and a page has none to give them.

    /// The box a line is typed into, by the id a row that writes the beginning of a line focuses.
    [<Literal>]
    let Box = "typing"

    /// The beginning of a line put in the box and the box focused, with nothing sent - the rest is
    /// the player's to type. The text travels escaped as it would on an address, so nothing in it can
    /// end the expression early.
    let private writing (text: string) =
        Ds.onClick $"$line = decodeURIComponent('{Uri.EscapeDataString text}'); document.getElementById('{Box}').focus()"

    /// A line sent, and every list it was picked from shut, back out to the board - the browser's
    /// side of a row that leaves. Each `<details>` keeps whatever the browser last set it to through
    /// a redraw, so shutting them here is what keeps them shut.
    let private leaving (line: string) =
        Ds.onClick (
            "[...document.querySelectorAll('details[open]')].filter(d => d.contains(el)).forEach(d => d.open = false); "
            + Ds.post $"{Say}?line={Uri.EscapeDataString line}"
        )

    let private picked (row: Keys.Row) =
        [ Elem.span [] [ Text.enc row.Says ]
          if row.Does <> "" then quiet row.Does ]

    let private turning line caption said =
        Elem.button [ Attr.class' "turn"; attr "title" line; attr "aria-label" said; posting line ] [ Text.enc caption ]

    /// One screen, and every screen its rows open, each one a `<details>` that the browser opens and
    /// shuts by itself - walking down a list is nothing the table hears about. `where` is the way
    /// down to it, which names each `<details>`: a board is patched in by morphing, and an id is what
    /// keeps one that was open open, and keeps it to the row it was opened from.
    let rec private listed heading (where: int list) (screen: Keys.Screen) =
        let row at (row: Keys.Row) =
            let pick =
                match row.Pick with
                | Keys.Sends line when row.Leaves ->
                    Elem.button [ Attr.class' "pick"; attr "title" line; leaving line ] (picked row)
                | Keys.Sends line -> Elem.button [ Attr.class' "pick"; attr "title" line; posting line ] (picked row)
                | Keys.Types text -> Elem.button [ Attr.class' "pick"; attr "title" $"{text}..."; writing text ] (picked row)
                | Keys.Opens under ->
                    let here = where @ [ at ]

                    Elem.details
                        [ Attr.id ("steer-" + (here |> List.map string |> String.concat "-"))
                          attr "data-preserve-attr" "open" ]
                        [ Elem.summary [ Attr.class' "pick" ] (picked row)
                          Elem.div [ Attr.class' "under" ] (listed Elem.h3 here under) ]

            Elem.li
                []
                [ match row.Turns with
                  | Some turn ->
                      turning (turn -1) "‹" "turn back"
                      pick
                      turning (turn 1) "›" "turn on"
                  | None -> pick ]

        [ heading [] [ Text.enc screen.Title ]
          yield! screen.Prose |> List.map note
          if not (List.isEmpty screen.Rows) then
              Elem.ul [ Attr.class' "picks" ] (screen.Rows |> List.mapi row)
          yield! screen.Note |> List.map note ]

    /// A board's rows as a panel to tap. The page turn and the way out of the outermost screen go at
    /// its foot, and the seal on its own beneath them, behind a second tap: a sealed turn cannot be
    /// walked back, which is why a terminal asks before it sends one too. The seal's `<details>` is
    /// let shut by every redraw on purpose - a yes is given to the board it was asked over.
    let panel (steered: Keys.Steered) =
        let foot =
            [ match steered.Pages with
              | Some turn ->
                  turning (turn -1) "‹" "the page before"
                  quiet "page"
                  turning (turn 1) "›" "the page after"
              | None -> ()
              match steered.Units with
              | Some line -> Elem.button [ Attr.class' "pick"; attr "title" line; posting line ] [ Text.raw "next unit" ]
              | None -> ()
              match steered.Screen.Backs with
              | Some line -> Elem.button [ Attr.class' "pick leave"; attr "title" line; posting line ] [ Text.raw "back" ]
              | None -> () ]

        Elem.section
            [ Attr.class' "steer" ]
            [ yield! listed Elem.h2 [] steered.Screen
              if not (List.isEmpty foot) then Elem.div [ Attr.class' "foot" ] foot
              match steered.Seals with
              | Some line ->
                  Elem.details
                      [ Attr.class' "seal" ]
                      [ Elem.summary [ Attr.class' "pick" ] [ Text.raw "Seal the turn" ]
                        note "A sealed turn cannot be walked back."
                        Elem.button [ Attr.class' "pick"; attr "title" line; posting line ] [ Text.raw "seal it" ] ]
              | None -> () ]

    /// A board with its panel drawn inside it, after everything else, so the two are one fragment
    /// patched in by one id and a panel can never outlive the board it was drawn for. A board in a
    /// browser is one `main#screen` - `Conforms` holds every game's to it - so the panel goes in
    /// before the last closing tag; anything else has it put on the end rather than lost.
    ///
    /// A board that shows its own rows has every one of them drawn on it to press already, and
    /// gets no panel at all.
    let steered (board: string) (rows: Keys.Steered) =
        if rows.Shown then
            board
        else

        let drawn = renderNode (panel rows)
        let closing = "</main>"
        let trimmed = board.TrimEnd()

        if trimmed.EndsWith closing then
            trimmed.Substring(0, trimmed.Length - closing.Length) + drawn + closing
        else
            board + drawn


    let private sheet =
        """
* { box-sizing: border-box; }
body {
  --edge: #6a6a72; --ground: #14141a; --raised: #1d1d25; --ink: #d8d8e0;
  margin: 0; padding: 1rem 1rem 6rem; background: var(--ground); color: var(--ink);
  font: 14px/1.5 ui-monospace, "Cascadia Mono", Consolas, monospace;
}
h1 { font-size: 1.1rem; font-weight: 600; margin: 0 0 1rem; }
h2 { font-size: .8rem; font-weight: 600; letter-spacing: .1em; text-transform: uppercase;
     color: var(--edge); margin: 0 0 .6rem; }
.block { margin: 0 0 1.4rem; }
.quiet { color: var(--edge); }
.note { color: var(--edge); max-width: 70ch; margin: .6rem 0 0; }
pre { margin: 0; white-space: pre-wrap; overflow-x: auto; }

.types {
  font: inherit; color: var(--edge); background: transparent; cursor: pointer;
  border: 1px solid var(--edge); border-radius: .25rem; padding: 0 .4rem;
}
@media (hover: hover) {
  .types:hover { color: var(--ground); background: var(--yours); border-color: var(--yours); }
}

.player, .entry { display: flex; gap: .6rem; align-items: baseline; }
.player.yours .who { color: var(--yours); }
.marker { color: var(--yours); width: 1.2rem; }
.who { min-width: 12ch; }
.said { max-width: 100ch; }

/* The shapes a described screen is built out of - a `Scene`, drawn by `Readers.Pages`.
   They are here rather than with a game because not one of them is one: a block beside
   another block, cells in rows, a wall round a cell and a glyph drawn large are what any
   game's screen is made of, and a game that had to write these again would be a game
   with an opinion about what a row is. `--cell` is the one measurement, because a grid's
   rows are shifted in halves of it. */
.beside { display: flex; gap: 1.4rem; flex-wrap: wrap; align-items: flex-start; }
.rows { display: table; border-spacing: .6rem 0; margin-left: -.6rem; }
.rows .row { display: table-row; }
.rows .row > span { display: table-cell; padding-bottom: .2rem; white-space: pre; }

.grid { --cell: 4.5rem; display: inline-flex; flex-direction: column; gap: 4px; margin: .2rem 0; }
.grid .row { display: flex; gap: 4px; }
.tile {
  min-width: var(--cell); min-height: var(--cell);
  display: flex; flex-direction: column; align-items: center; justify-content: center;
  border: 1px solid var(--edge); border-radius: .4rem; background: var(--raised);
}
.tile h3 { font-size: .7rem; font-weight: 600; margin: 0 0 .2rem; color: var(--edge); }
.tile .types { width: 100%; height: 100%; border: none; background: transparent; }
@media (hover: hover) { .tile:hover { border-color: var(--yours); } }
.grid .hole { visibility: hidden; }
.big { font-size: 2.2rem; font-weight: 700; line-height: 1; }

/* A field: many small cells rather than a few big ones, one glyph each, laid out so that the
   legend across the top sits over the column it names. The moods a game gives a cell arrive
   here as further classes on `.speck`, and it is the game's own sheet that says what they
   look like - nothing general could know what turning, or landing, or lit is. */
.field { display: inline-flex; flex-direction: column; margin: .3rem 0 .6rem; line-height: 1.25; }
.field .row { display: flex; white-space: pre; }
.field .label, .field .legend { color: var(--edge); }
.field .speck { display: inline-block; width: 1ch; text-align: center; }

/* The rows a game steers by, to be tapped. Sized for a thumb rather than a pointer: every
   control is a whole line wide and at least 44px tall, and what shows it was pressed is
   :active, since a phone has nothing to hover with. */
.steer { margin: 1.4rem 0 0; max-width: 60ch; }
.steer h3 { font-size: .8rem; font-weight: 600; color: var(--edge); margin: 0 0 .4rem; }
.steer .picks { list-style: none; margin: .6rem 0 0; padding: 0;
                display: flex; flex-direction: column; gap: .4rem; }
.steer .picks > li { display: flex; gap: .4rem; align-items: flex-start; }
.steer .picks > li > .pick, .steer .picks > li > details { flex: 1; min-width: 0; }
.steer .pick, .steer .turn {
  font: inherit; color: var(--ink); background: var(--raised); cursor: pointer;
  border: 1px solid var(--edge); border-radius: .4rem; min-height: 44px; padding: .55rem .8rem;
  touch-action: manipulation; -webkit-tap-highlight-color: transparent; user-select: none;
}
.steer .pick { display: flex; flex-wrap: wrap; gap: 0 .8rem; align-items: baseline;
               width: 100%; text-align: left; }
.steer .turn { min-width: 44px; padding: .55rem 0; text-align: center; }
.steer summary { list-style: none; }
.steer summary::-webkit-details-marker { display: none; }
.steer summary::after { content: "+"; margin-left: auto; color: var(--edge); }
.steer details[open] > summary::after { content: "-"; }
.steer details[open] > summary { border-color: var(--yours); }
.steer .under { margin: .4rem 0 0 .6rem; padding-left: .6rem; border-left: 1px solid var(--edge); }
.steer .foot { display: flex; flex-wrap: wrap; gap: .4rem; align-items: center; margin-top: .6rem; }
.steer .foot .leave { width: auto; margin-left: auto; }
.steer .seal { margin-top: 1rem; }
.steer .seal > summary { border-style: dashed; }
.steer .seal > button { margin-top: .6rem; border-color: var(--yours); }
.steer .pick:active, .steer .turn:active {
  color: var(--ground); background: var(--yours); border-color: var(--yours);
}
.steer .pick:active .quiet { color: var(--ground); }
.steer .pick:focus-visible, .steer .turn:focus-visible { outline: 2px solid var(--yours); outline-offset: 1px; }
@media (hover: hover) {
  .steer .pick:hover, .steer .turn:hover { border-color: var(--yours); }
}

#told {
  position: fixed; right: 1rem; bottom: 4.5rem; max-height: 60vh; width: min(60ch, 45vw);
  overflow: auto; padding: .8rem; border: 1px solid var(--edge); border-radius: .4rem;
  background: var(--raised); box-shadow: 0 .5rem 1.5rem #0008;
}
#told:empty { display: none; }

.prompt {
  position: fixed; left: 0; right: 0; bottom: 0; display: flex; gap: .5rem;
  padding: .7rem 1rem; background: var(--raised); border-top: 1px solid var(--edge);
}
.prompt input {
  flex: 1; font: inherit; color: var(--ink); background: var(--ground);
  border: 1px solid var(--edge); border-radius: .25rem; padding: .35rem .6rem;
}
.prompt input:focus { outline: none; border-color: var(--yours); }

.door { display: flex; gap: .5rem; max-width: 44ch; }
.door input {
  flex: 1; font: inherit; color: var(--ink); background: var(--ground);
  border: 1px solid var(--edge); border-radius: .25rem; padding: .35rem .6rem;
}
.door input:focus { outline: none; border-color: var(--yours); }

.corner { position: fixed; top: .6rem; right: 1rem; z-index: 1;
          display: flex; gap: .6rem; align-items: flex-start; }
.colours summary { color: var(--edge); cursor: pointer; list-style: none; }
.colours form {
  display: grid; grid-template-columns: auto auto; gap: .4rem .6rem; align-items: center;
  margin-top: .5rem; padding: .8rem; border: 1px solid var(--edge); border-radius: .4rem;
  background: var(--raised);
}
.colours label { display: contents; color: var(--edge); }
.colours select {
  font: inherit; color: var(--ink); background: var(--ground);
  border: 1px solid var(--edge); border-radius: .25rem; padding: .1rem .3rem;
}
.colours button { grid-column: 1 / -1; }
"""

    /// The table's one voice. Three sounds, made out of nothing the page had to fetch, because a
    /// board that could not be heard until a file arrived would be silent for the first move of
    /// every game. A browser will not let a page make a noise before somebody has touched it, so
    /// the first touch is what wakes it, and until then this quietly does nothing at all.
    let private sounding =
        String.concat
            ""
            [ "let horn=null;const wake=()=>{try{horn=horn||new (window.AudioContext||window.webkitAudioContext)();"
              "if(horn.state===`suspended`)horn.resume()}catch(e){}};"
              "addEventListener(`pointerdown`,wake);addEventListener(`keydown`,wake);"

              // Five recipes: the notes to play, how far apart, how loud, how long each rings and
              // what shape of wave it is. A tap is one low blip; a chime and a fanfare climb, the
              // fanfare further and brighter; ready is a single clear note that says the board is
              // yours again; a knell falls rather than climbs, lower and slower than any of them.
              "const ways={"
              "tap:[[392],0.00,0.045,0.13,`triangle`],"
              "chime:[[659.25,987.77],0.07,0.06,0.19,`triangle`],"
              "fanfare:[[523.25,659.25,783.99,1046.5],0.075,0.075,0.28,`triangle`],"
              "ready:[[587.33],0.00,0.06,0.30,`sine`],"
              "knell:[[329.63,220],0.16,0.07,0.55,`sine`]};"

              "window.rang=w=>{wake();if(!horn||horn.state!==`running`)return;"
              "const way=ways[w];if(!way)return;"
              "const[notes,apart,loud,ring,shape]=way;const at=horn.currentTime;"
              "notes.forEach((hz,i)=>{const o=horn.createOscillator(),g=horn.createGain();"
              "o.type=shape;o.frequency.value=hz;const from=at+i*apart;"
              "g.gain.setValueAtTime(0.0001,from);g.gain.exponentialRampToValueAtTime(loud,from+0.012);"
              "g.gain.exponentialRampToValueAtTime(0.0001,from+ring);"
              "o.connect(g);g.connect(horn.destination);o.start(from);o.stop(from+ring+0.02)})}" ]

    /// How long the page goes without hearing from the table before deciding it has gone: six of
    /// the beats the wire sends every fifteen seconds, so one slow beat is not a lost table. Then
    /// how soon it first tries to reach the table again, and how long between tries after that.
    [<Literal>]
    let private Silence = 90000

    [<Literal>]
    let private FirstTry = 1000

    [<Literal>]
    let private Between = 3000

    let private holding =
        String.concat
            ""
            [ "let beat=0,going=false;"
              "const regain=()=>{if(going)return;going=true;"
              $"const said=document.getElementById('{Told}');"
              "if(said)said.textContent='The table stopped answering. Trying to reach it again...';"
              "const again=()=>fetch(location.href,{method:'HEAD',cache:'no-store'})"
              $".then(()=>location.reload()).catch(()=>setTimeout(again,{Between}));"
              $"setTimeout(again,{FirstTry})}};"
              $"const watch=()=>{{clearTimeout(beat);beat=setTimeout(regain,{Silence})}};"
              "window.alive=watch;watch();"
              "document.addEventListener('datastar-fetch',e=>{"
              "const doing=e.detail?e.detail.type:'';"
              "if(doing==='retries-failed')regain();else if(doing==='started')watch()});" ]

    let private answering =
        String.concat
            ""
            [ "const calm=document.title;let marked=false;"
              "const settle=()=>{if(marked){marked=false;document.title=calm}};"
              "addEventListener('focus',settle);"
              "addEventListener('visibilitychange',()=>{if(!document.hidden)settle()});"
              "window.nudged=()=>{if(document.hasFocus())return;"
              "marked=true;document.title='Your turn - '+calm;"
              "if(window.Notification"
              "?Notification.permission==='granted':false){"
              "const said=new Notification('Your turn',{body:calm,tag:'turn',renotify:true});"
              "said.onclick=()=>{window.focus();said.close()}}};"
              $"const asking=document.getElementById('{Notify}');"
              "if(window.Notification?Notification.permission==='default':false)"
              "asking.onclick=()=>Notification.requestPermission().then(()=>asking.remove());"
              "else asking.remove()" ]

    let private colours palette =
        let choosing (slot: Slot) =
            let holding = Palette.inSlot slot palette

            Elem.label
                []
                [ Text.enc slot.Key
                  Elem.select
                      [ attr "name" "colours" ]
                      (Palette.shades
                       |> List.map (fun shade ->
                           Elem.option
                               ([ attr "value" $"{slot.Key}={shade.Name}" ]
                                @ (if shade.Name = holding.Name then [ attr "selected" "selected" ] else []))
                               [ Text.enc shade.Name ])) ]

        Elem.details
            [ Attr.class' "colours" ]
            [ Elem.summary [] [ Text.raw "colours" ]
              Elem.form
                  [ attr "method" "get"; attr "action" "/" ]
                  ((Palette.slots palette |> List.map choosing)
                   @ [ Elem.button [ Attr.class' "types" ] [ Text.raw "redraw" ] ]) ]

    let private styles shell palette =
        let named =
            Palette.slots palette
            |> List.map (fun slot -> $"  --{slot.Key}: {Palette.paint (Palette.inSlot slot palette)};")

        String.concat Environment.NewLine ([ ":root {" ] @ named @ [ "}"; sheet; shell.Sheet ])

    let private streaming =
        { RequestOptions.Defaults with
            OpenWhenHidden = true }

    let private steering (keys: (string * string) list) =
        match keys with
        | [] -> ""
        | keys ->
            let table =
                keys
                |> List.map (fun (key, line) -> $"'{key}':'{Uri.EscapeDataString line}'")
                |> String.concat ","

            String.concat
                ""
                [ $"const steer={{{table}}};"
                  "addEventListener('keydown',e=>{"
                  "const at=document.activeElement;"
                  "const typing=at?at.tagName==='INPUT'||at.tagName==='TEXTAREA':false;"
                  "if(typing)return;"
                  "const line=steer[e.key];if(!line)return;e.preventDefault();"
                  $"fetch('{Say}?line='+line,{{method:'POST'}}).catch(()=>{{}})}})" ]

    let private head shell palette scripts =
        Elem.head
            []
            ([ Elem.meta [ Attr.create "charset" "utf-8" ]
               Elem.meta [ Attr.name "viewport"; Attr.content "width=device-width, initial-scale=1" ]
               Elem.title [] [ Text.enc shell.Title ]
               Elem.style [] [ Text.raw (styles shell palette) ] ]
             @ scripts)

    /// How many of its own faults a page reports to the table before going quiet, so that a page
    /// stuck in a loop says so a few times rather than for ever.
    [<Literal>]
    let private Reports = 8

    let private telling =
        String.concat
            ""
            [ $"let left={Reports};const tell=w=>{{if(left-->0)fetch('{Amiss}',{{method:'POST',body:w}}).catch(()=>{{}})}};"
              "addEventListener('error',e=>tell((e.message||'')+' at '+(e.filename||'')+':'+(e.lineno||0)));"
              "addEventListener('unhandledrejection',e=>tell('unsettled: '+e.reason))" ]

    let page shell palette =
        let asked = Uri.EscapeDataString(Palette.write palette)

        renderHtml (
            Elem.html
                [ Attr.lang "en" ]
                [ head
                      shell
                      palette
                      [ Elem.script [] [ Text.raw telling ]
                        Elem.script [ attr "type" "module"; Attr.src Client ] [] ]
                  Elem.body
                      [ Ds.signals nothingTyped
                        Ds.onInit (Ds.get ($"{Stream}?colours={asked}", streaming)) ]
                      [ Elem.div
                            [ Attr.class' "corner" ]
                            [ Elem.button
                                  [ Attr.class' "types"
                                    Attr.id Notify
                                    attr "title" "say so out loud when the turn comes round and you are looking elsewhere" ]
                                  [ Text.raw Notify ]
                              colours palette ]
                        Elem.main [ Attr.id Screen ] [ Elem.h1 [] [ Text.raw "Sitting down..." ] ]
                        Elem.aside [ Attr.id Told ] []
                        Elem.div
                            [ Attr.class' "prompt" ]
                            [ Elem.input
                                  [ Attr.id Box
                                    valued (Ds.bind "line")
                                    Ds.onEvent ("keydown", $"evt.key === 'Enter' ? {Ds.post Say} : null")
                                    attr "autofocus" "autofocus"
                                    Attr.autocomplete "off"
                                    attr "placeholder" shell.Placeholder ]
                              Elem.button [ Attr.class' "types"; Ds.onClick (Ds.post Say) ] [ Text.raw "send" ] ]
                        Elem.script [] [ Text.raw sounding ]
                        Elem.script [] [ Text.raw answering ]
                        Elem.script [] [ Text.raw holding ]
                        Elem.script [] [ Text.raw (steering shell.Keys) ] ] ]
        )

    let locked shell palette (again: bool) =
        renderHtml (
            Elem.html
                [ Attr.lang "en" ]
                [ head shell palette []
                  Elem.body
                      []
                      [ Elem.main
                            [ Attr.id Screen ]
                            [ Elem.h1 [] [ Text.raw "There is a word at the door" ]
                              block
                                  "The word"
                                  [ Elem.form
                                        [ attr "method" "get"; attr "action" "/"; Attr.class' "door" ]
                                        [ Elem.input
                                              [ attr "name" Reach.Asked
                                                attr "autofocus" "autofocus"
                                                Attr.autocomplete "off"
                                                attr "placeholder" "the word whoever opened the table read out" ]
                                          Elem.button [ Attr.class' "types" ] [ Text.raw "sit down" ] ]
                                    note (
                                        if again then
                                            "That is not the word for this table. Whoever opened it can read it out again."
                                        else
                                            "Whoever opened this table was shown a word for it. It goes here, or on the end of the address."
                                    ) ] ] ] ]
        )

    type Row =
        { Where: string
          Name: string
          Stage: string
          Seats: string
          Sitters: string
          Spare: bool }

    let house shell palette (opening: int list) (rows: Row list) =
        let table (row: Row) =
            Elem.li
                [ Attr.class' (if row.Spare then "spare" else "taken") ]
                [ Elem.a [ Attr.href row.Where; Attr.class' "types" ] [ Text.enc (if row.Spare then "sit down" else "look on") ]
                  Elem.span [] [ Text.enc $"{row.Stage} - {row.Seats}" ]
                  quiet row.Name
                  note row.Sitters ]

        renderHtml (
            Elem.html
                [ Attr.lang "en" ]
                [ head shell palette []
                  Elem.body
                      []
                      [ Elem.main
                            [ Attr.id Screen ]
                            [ Elem.h1 [] [ Text.enc shell.Title ]
                              block
                                  "Open a table"
                                  [ Elem.form
                                        [ attr "method" "post"; attr "action" Open; Attr.class' "opening" ]
                                        [ for players in opening do
                                              Elem.button
                                                  [ Attr.class' "types"; attr "name" "players"; attr "value" (string players) ]
                                                  [ Text.enc $"for {players}" ] ] ]
                              block
                                  "Tables"
                                  [ match rows with
                                    | [] -> note "None yet. Open one, and read its address out to whoever is playing."
                                    | rows -> Elem.ul [ Attr.class' "tables" ] [ for row in rows -> table row ] ] ] ] ]
        )
