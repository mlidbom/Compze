function Format-CompzeMeasurementRoundMeans($combinationsMeasured, $Rounds) {
    function Format-Mean($records, $property) {
        $total = 0.0
        foreach ($record in $records) {
            if ($null -eq $record.$property) { return 'n/a' }
            $total += $record.$property
        }
        ($total / $records.Count).ToString('0.##', [cultureinfo]::InvariantCulture)
    }

    '# Mean over successful measurement rounds'
    foreach ($comparison in $combinationsMeasured) {
        ""
        "## $($comparison.Combination)"
        foreach ($series in $comparison.Checkouts) {
            if (-not $series.Runs.Count) { "$($series.Checkout) — 0/$Rounds rounds averaged." }
        }
        foreach ($server in ($comparison.Checkouts.Runs.Servers.Server | Select-Object -Unique)) {
            ""
            "### $server"
            '| Checkout | Rounds averaged | Connections started | Server processor-s | Run s | Most clients at once (idle + active) | Connections started on DbPool databases | Most on DbPool databases at once | Server processes started | Durable writes |'
            '|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|'
            foreach ($series in $comparison.Checkouts) {
                $runs = @($series.Runs | Where-Object { $_.Servers.Server -contains $server })
                if (-not $runs.Count) { continue }
                $rows = @($runs.Servers | Where-Object Server -eq $server)
                $cells = @(
                    $series.Checkout
                    "$($runs.Count)/$Rounds"
                    Format-Mean $rows ConnectionsStarted
                    Format-Mean $rows ServerProcessorSeconds
                    Format-Mean $runs RunSeconds
                    "$(Format-Mean $rows MostClients) ($(Format-Mean $rows IdleAtMostClients) + $(Format-Mean $rows ActiveAtMostClients))"
                    Format-Mean $rows ConnectionsStartedOnDbPoolDatabases
                    Format-Mean $rows MostDbPoolClients
                    Format-Mean $rows ServerProcessesStarted
                    "$(Format-Mean $rows DurableWrites) $($rows[0].DurableWriteUnit)"
                )
                "| $($cells -join ' | ') |"
            }
        }
    }
}
