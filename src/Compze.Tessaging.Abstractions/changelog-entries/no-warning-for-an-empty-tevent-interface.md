- **.NET's warning CA1040 (avoid empty interfaces) is suppressed on tevent interfaces,** in code that turns it on. A tevent interface may
  say all there is to say by its type. Since 0.108.0-alpha, when `ITevent` lost its one internal member, each one without members got
  the warning. A suppression of your own can go.
