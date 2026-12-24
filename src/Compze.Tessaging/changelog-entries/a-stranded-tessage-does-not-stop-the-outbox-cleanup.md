- **Fixed: once an endpoint had stranded a tessage, its outbox stored everything it delivered to the same receiver
  afterwards, for good.** An endpoint strands an exactly-once tessage when the endpoint it is for comes back no longer
  handling the tessage's type, or no longer subscribing to it. Nothing was lost or delivered twice, but the outbox's tables
  grew. Now only the stranded tessages themselves stay stored.
  - **What has piled up is deleted without anything to do:** up to 500 tessages a second for each receiver, from the next
    tessage it acknowledges on.
