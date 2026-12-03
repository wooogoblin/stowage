using Stowage.Core.Settings;

namespace Stowage.Service.Transmission {
    public class TransmissionSessionState {
        readonly object syncRoot = new();
        string? url;
        string? user;
        ITransmissionRpcDialect? dialect;
        string? sessionId;

        public ITransmissionRpcDialect? Dialect {
            get {
                lock(syncRoot) {
                    return dialect;
                }
            }
            set {
                lock(syncRoot) {
                    dialect = value;
                }
            }
        }

        public string? SessionId {
            get {
                lock(syncRoot) {
                    return sessionId;
                }
            }
            set {
                lock(syncRoot) {
                    sessionId = value;
                }
            }
        }

        public void SwitchTo(TransmissionConnection connection) {
            lock(syncRoot) {
                if(connection.Url == url && connection.User == user) {
                    return;
                }

                url = connection.Url;
                user = connection.User;
                dialect = null;
                sessionId = null;
            }
        }

        public void ResetDialect() {
            Dialect = null;
        }
    }
}
