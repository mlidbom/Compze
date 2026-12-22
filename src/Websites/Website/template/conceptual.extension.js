// DocFX calls these two before and after it makes the model that a page is rendered from.

exports.preTransform = function (model) {
  return model;
}

// "Edit this page" leads to the page's file on GitHub. DocFX finds the pages in a project's _docs folders through the
// junctions that Ensure-CoLocatedDocsJunctions.ps1 makes, which the repository doesn't have, so their links get the address
// of the project's own folder: src/Websites/Website/Compze/Teventive/ becomes src/Compze.Teventive/.
exports.postTransform = function (model) {
  if (model.docurl) {
    model.docurl = model.docurl.replace(/\/src\/Websites\/Website\/Compze\/([^\/]+)\//, '/src/Compze.$1/');
  }
  return model;
}
