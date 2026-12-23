- **An endpoint stores the tessage types a peer handles with one `INSERT`,** where each type had an `INSERT` and a
  parameter of its own. What is stored is the same.
  - **Connecting to a peer is faster.** SQL Server compiled the old statement anew, in each database, whenever the number
    of types changed. For 226 types, that first save took 174 to 192 ms, and takes 3 to 16 ms now. Later saves took 15 to
    20 ms, and take 7 to 8 ms.
  - **Fixed: an endpoint couldn't connect to a peer that handles more than about 2,100 types.** SQL Server allows a command
    no more than 2,100 parameters.
