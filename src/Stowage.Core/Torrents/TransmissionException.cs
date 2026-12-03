namespace Stowage.Core.Torrents {
    public class TransmissionException(string message, Exception? inner) : Exception(message, inner) {
    }
}
