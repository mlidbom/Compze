- **A stored member holds a value when any sample holds a value in it for its type, wherever the type sits.** The check
  of members that no sample holds a value in judged each member by its path, so a type held in two places, such as an
  image's text that a real image never has where the same type's text is filled elsewhere, had to be given a value it
  can't have. Values of collections and dictionaries behind an interface are now followed to their types too.
