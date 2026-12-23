- **Requires MySQL 8.0.4 or later,** for `JSON_TABLE`, with which an endpoint now stores the tessage types a peer handles.
- **An endpoint stores the tessage types a peer handles with one `INSERT`,** where each type had an `INSERT` and a
  parameter of its own. What is stored is the same. A save of 226 types took 13 to 20 ms, and takes 6 to 7 ms.
