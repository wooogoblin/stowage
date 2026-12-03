using Stowage.Core.Texts;

namespace Stowage.Core.Execution {
    public class LibraryPathException(LocalizedText text) : PlacementException(text) {
    }
}
