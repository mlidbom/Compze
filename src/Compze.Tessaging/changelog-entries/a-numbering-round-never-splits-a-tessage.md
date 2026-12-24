- **Fixed: two endpoints could receive two of the same exactly-once tevents in opposite orders.** It could happen when more than
  500 deliveries waited to be sent at once, while another unit of work that had published to both endpoints was just
  committing. The two tevents came from units of work that committed at about the same time, which may come in either order,
  but in the same order to every endpoint. Each endpoint still received every tevent once.
