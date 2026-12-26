- **Fixed: a unit of work didn't say why it rolled back when the first publish on a new taggregate had failed,** and the code
  had caught the exception. The message was only `_id._assert().NotNull()`. Now it says that a publish failed, and on which
  class.
