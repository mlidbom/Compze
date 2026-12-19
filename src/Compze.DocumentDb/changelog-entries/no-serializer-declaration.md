- **Breaking: the document db serializes its documents with nothing declared.** Delete `SystemTextJsonDocumentDbSerializer()`
  from your container's composition: it is gone.
