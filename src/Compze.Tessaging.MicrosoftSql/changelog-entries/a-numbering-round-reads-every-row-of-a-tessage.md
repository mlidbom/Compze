- **Fixed: two endpoints could receive two of the same exactly-once tevents in opposite orders.** It took a unit of work that was rolled
  back and attempted again with the same tevents, and the outbox reading what waited to be sent in the instant between two
  of the rows that the second attempt wrote. Each endpoint still received every tevent once.
