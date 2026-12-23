namespace Prototyping.Net

open System
open System.Net.Http
open System.Threading
open System.Threading.Tasks
open Microsoft.AspNetCore.Http.Connections.Client
open Microsoft.AspNetCore.SignalR.Client
open Prototyping.Table

module Client =

    // Backing off by doubling up to half a minute, and then trying at that for as long as the console
    // is left running. A table that is restarted while somebody is away should still be there when
    // they come back to the keyboard.
    type private Patient() =
        interface IRetryPolicy with
            member _.NextRetryDelay(context: RetryContext) =
                Nullable(TimeSpan.FromSeconds(min 30.0 (2.0 ** float (min context.PreviousRetryCount 5))))

    let private show (text: string) =
        System.Console.Write text
        System.Console.Write "> "
        System.Console.Out.Flush()

    let private bell () =
        System.Console.Write '\a'
        System.Console.Out.Flush()

    let private ring rings =
        if rings then bell ()

        Screens.marking true

    let private looked () = Screens.marking false

    let private wait (task: Task) = task.GetAwaiter().GetResult()

    /// What the table has said to a console that draws it, which is two threads' business: it arrives
    /// on one and is drawn on another. `Begun` is whether a board has come to be played on, rather
    /// than the one that says who the table is waiting for, and until it has, what was said on
    /// arriving stays up whatever is typed - it is what the others are to be told, at the machine
    /// that opened the table.
    [<NoComparison; NoEquality>]
    type private Standing =
        {
            Board: string
            Rows: Keys.Steered option
            Said: string list
            Begun: bool

            /// The table has nothing more for this console, and what was `Said` is the last of it.
            Over: bool
            Changes: int
        }

    type private Hearing(opening: string list) =
        let gate = obj ()

        let mutable standing =
            { Board = ""
              Rows = None
              Said = opening
              Begun = false
              Over = false
              Changes = 0 }

        member _.Change change =
            lock gate (fun () ->
                standing <-
                    { change standing with
                        Changes = standing.Changes + 1 })

        member _.Now = lock gate (fun () -> standing)

        member this.Told text =
            this.Change(fun was -> { was with Said = was.Said @ [ text ] })

        /// A line has been sent, so what is said from here is the answer to it.
        member this.Spoken() =
            this.Change(fun was -> if was.Begun then { was with Said = [] } else was)

    /// How long a window has to have been one size before the table is told of it, so that dragging
    /// its corner across the desktop is one thing said rather than fifty.
    let private Settled = 80

    /// The status a door answered with, wherever the client library buried it - which is what says
    /// whether the table refused us or nothing answered at all.
    let rec private statusOf (problem: exn) =
        match problem with
        | :? HttpRequestException as http when http.StatusCode.HasValue -> Some(int http.StatusCode.Value)
        | :? AggregateException as several -> several.InnerExceptions |> Seq.tryPick statusOf
        | _ ->
            match problem.InnerException with
            | null -> None
            | inner -> statusOf inner

    /// Sits down at a table and stays until it is over. `before` is what to keep in sight until
    /// play begins, for whoever opened the table at this same machine.
    ///
    /// A console with keys to press and a window to draw in says how wide that is, and is sent boards
    /// with their rows, to be steered as they are at one keyboard. One without - a pipe at either end
    /// - prints what it is sent and reads lines.
    let join game given resuming code table rings before (chosen: View<_, _, _>) =
        let drawing = Screens.steering () && not System.Console.IsOutputRedirected
        let hearing = Hearing before

        /// Something said: under the board where there is one drawn, and otherwise printed.
        let said lines =
            if drawing then
                hearing.Told(String.concat Environment.NewLine lines)
            else
                printfn ""
                lines |> List.iter (printfn "%s")

        let where =
            match table with
            | Some name -> $"{Protocol.Path}/{name}"
            | None -> Protocol.Path

        match Reach.endpoint where given with
        | Error problem ->
            eprintfn "%s" problem
            1
        | Ok url ->

        let connection =
            HubConnectionBuilder()
                .WithUrl(
                    url,
                    fun (options: HttpConnectionOptions) ->
                        match code with
                        | Some code -> options.Headers[Reach.Header] <- code
                        | None -> ()
                )
                .WithAutomaticReconnect(Patient())
                .Build()

        connection.ServerTimeout <- Protocol.GivenUp
        connection.HandshakeTimeout <- Protocol.Handshake
        connection.KeepAliveInterval <- Protocol.KeepAlive

        let token = ref (resuming |> Option.defaultValue "")

        // Set once the table has nothing more for this console - it got up, or it was turned away -
        // so that the prompt is not left waiting for lines nothing will answer.
        let over = new ManualResetEventSlim(false)
        let turned = ref false

        // How wide this window was when the table was last told, or nothing where there is no telling
        // it: no window, or a table from before one could be told.
        let told = ref None

        let sitDown () : Task =
            task {
                if drawing then
                    let across = Screens.across ()

                    try
                        do! connection.InvokeAsync(Protocol.Call.Window, box across)
                        told.Value <- Some across
                    with :? Microsoft.AspNetCore.SignalR.HubException ->
                        told.Value <- None

                do!
                    connection.InvokeAsync(
                        Protocol.Call.Join,
                        box token.Value,
                        box chosen.Name,
                        box (Palette.write chosen.Palette)
                    )
            }

        let again () =
            Launch.written game (Launch.Join(given, Some token.Value, code, table))

        let finish why =
            if drawing then hearing.Change(fun was -> { was with Said = why; Over = true }) else said why

            over.Set()

        connection.On<int, string>(
            Protocol.Call.Seated,
            fun seat mine ->
                // Sitting down again at the seat it had is nothing to be told twice.
                if not drawing || token.Value <> mine then
                    token.Value <- mine

                    said
                        [ $"You are at seat {seat}. If you drop, this brings you back to it:"
                          ""
                          $"  {again ()}" ]
        )
        |> ignore

        let shown board rows begun =
            if drawing then
                hearing.Change(fun was ->
                    { was with
                        Board = board
                        Rows = rows
                        Begun = was.Begun || begun })
            else
                show board

        // A table that has not been told of a window sends every board as a `Screen`, and says
        // nothing of whether play has begun.
        connection.On<string>(Protocol.Call.Screen, (fun board -> shown board None (Option.isNone told.Value)))
        |> ignore

        connection.On<string, string>(Protocol.Call.Steered, (fun board rows -> shown board (Carried.read rows) true))
        |> ignore

        connection.On<string>(
            Protocol.Call.Told,
            fun text -> if drawing then hearing.Told text else show (text + Environment.NewLine)
        )
        |> ignore

        connection.On<string>(
            Protocol.Call.TurnedAway,
            fun why ->
                turned.Value <- true
                finish [ why ]
        )
        |> ignore

        connection.On<string>(
            Protocol.Call.GotUp,
            fun (why: string) ->
                // The line was given when the seat was, and has been drawn over since.
                finish
                    [ why
                      if drawing then
                          ""
                          $"  {again ()}" ]
        )
        |> ignore

        connection.On(Protocol.Call.Nudged, Action(fun () -> ring rings)) |> ignore

        // A sound the board made is not a summons, so this does not mark the window title the way a
        // nudge does - and a terminal keeps its one bell for the sounds that are worth one.
        connection.On<string>(
            Protocol.Call.Rang,
            fun word ->
                match Sound.byWord word with
                | Some sound when rings && Sound.worthABell sound -> bell ()
                | Some _
                | None -> ()
        )
        |> ignore

        connection.add_Reconnecting (fun _ ->
            said [ "The table stopped answering. Your seat is kept - still trying to reach it." ]
            if not drawing then show ""
            Task.CompletedTask)

        // The connection comes back with a new id, so the table has no idea it is the same console.
        // Sitting down again with the token it was given is what claims the same seat back.
        connection.add_Reconnected (fun _ ->
            if drawing then
                hearing.Change(fun was ->
                    { was with
                        Said = [ "Back at the table." ] })
            else
                said [ "Back at the table." ]

            sitDown ())

        let rec arriving attempts =
            try
                wait (connection.StartAsync())
                true
            with problem ->
                match statusOf problem with
                | Some 401
                | Some 403 ->
                    match code with
                    | None -> eprintfn "That table has a word at its door. Say it with --code <word>."
                    | Some _ -> eprintfn "That table has a word at its door, and that is not it."

                    false
                | Some 429 ->
                    eprintfn "That door has heard too many wrong words lately and is not answering for the moment."
                    eprintfn "Try again in a few seconds."
                    false
                | Some status ->
                    eprintfn "Something at %s answered %d, which is not a table." url status
                    false
                | None when attempts <= 1 ->
                    eprintfn "Nothing answered at %s. Is the table open, and is that its address?" url
                    false
                | None ->
                    eprintfn "No answer from %s yet - trying again." url
                    Thread.Sleep 2000
                    arriving (attempts - 1)

        if not (arriving 3) then
            1
        else

        wait (sitDown ())

        let say line =
            looked ()

            try
                wait (connection.InvokeAsync(Protocol.Call.Say, box line))
            with _ ->
                match Playable.read game line with
                // Getting up from a table that cannot be reached is still getting up.
                | Ok Leave when not over.IsSet ->
                    finish
                        [ "The table is not answering, so it has not been told you are up. Your seat is kept:"
                          ""
                          $"  {again ()}" ]
                | _ when over.IsSet -> ()
                | _ ->
                    said [ "That did not reach the table. Say it again in a moment." ]
                    if not drawing then show ""

        let rec reading () =
            match System.Console.ReadLine() with
            | null -> ()
            | line ->
                say line
                if not over.IsSet then reading ()

        // A window made another size is told to the table, which answers with a board that fits it.
        // Until that comes, the last one is folded into it.
        let telling () =
            match told.Value with
            | Some was when was <> Screens.across () ->
                let rec settled was =
                    Thread.Sleep Settled
                    let now = Screens.across ()
                    if now = was then now else settled now

                let across = settled (Screens.across ())
                told.Value <- Some across

                // Out of reach just now, it is told on sitting down again.
                try
                    connection.SendAsync(Protocol.Call.Window, box across) |> ignore
                with _ ->
                    ()
            | Some _
            | None -> ()

        let drawn = ref 0

        let before () =
            telling ()
            let now = hearing.Now
            drawn.Value <- now.Changes

            if now.Over then
                None
            else
                Some
                    { Above = now.Board
                      Said = String.concat Environment.NewLine now.Said
                      Rows = now.Rows }

        let stirred () = hearing.Now.Changes <> drawn.Value

        let rec steering at =
            match Screens.askingAs chosen.Says before stirred at with
            | None, _ -> ()
            | Some line, at when Commands.refreshes line -> steering at
            | Some line, at ->
                hearing.Spoken()
                say line
                steering at

        if drawing then
            steering []
            Screens.cleared ()
            hearing.Now.Said |> List.iter (printfn "%s")
        else
            let hands =
                Thread(
                    ThreadStart(fun () ->
                        reading ()
                        over.Set()),
                    IsBackground = true
                )

            hands.Start()
            over.Wait()

        wait (connection.StopAsync())
        looked ()
        if turned.Value then 1 else 0
