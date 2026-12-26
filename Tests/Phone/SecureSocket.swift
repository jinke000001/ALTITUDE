import Network
import Foundation
import Security

@main final class Probe {
    static var listener:NWListener?
    static var sender:NWConnection?
    static var receiver:NWConnection?
    static let good = LinkTransport.secret()
    static var wrong = false

    static func observe(_ peer:NWConnection,_ label:String) {
        peer.stateUpdateHandler = { state in
            switch state {
            case .ready:
                guard let meta=peer.metadata(definition:NWProtocolTLS.definition) as? NWProtocolTLS.Metadata else {print("No TLS");exit(3)}
                let suite = sec_protocol_metadata_get_negotiated_tls_ciphersuite(meta.securityProtocolMetadata)
                let proto = sec_protocol_metadata_get_negotiated_tls_protocol_version(meta.securityProtocolMetadata)
                print(label,"TLS", String(proto.rawValue,radix:16), "cipher suite", String(suite.rawValue,radix:16))
                if label == "host" {
                    peer.receiveMessage{ data, _, _,_ in
                        guard data == Data("hello".utf8), !wrong else {print("FAIL unexpected message");exit(6)}
                        print("PASS encrypted round trip to host")
                        sender?.cancel(); receiver?.cancel()
                        wrong=true
                        DispatchQueue.main.asyncAfter(deadline:.now()+0.1){connect()}
                    }
                } else {
                    LinkTransport.send("hello", to: peer){_ in}
                }
            case .failed(let error),.waiting(let error):
                print(label, error)
                if wrong, case .tls = error { print("PASS different PSK rejected");exit(0) }
                exit(4)
            default: break
            }
        }
        peer.start(queue:.main)
    }
    static func connect(){
        let p=LinkTransport.configure(key:wrong ? LinkTransport.secret() : good)
        p.defaultProtocolStack.applicationProtocols.insert(LinkTransport.socket(),at:0)
        let client=NWConnection(to:.url(URL(string:"wss://127.0.0.1:\(listener!.port!.rawValue)/")!),using:p)
        sender=client
        observe(client,"sender")
    }
    static func main() throws{
        let params=LinkTransport.configure(key:good,local:.loopback)
        params.defaultProtocolStack.applicationProtocols.insert(LinkTransport.socket(),at:0)
        listener=try NWListener(using:params)
        listener?.newConnectionHandler={ peer in receiver=peer; observe(peer,"host") }
        listener?.stateUpdateHandler={ state in
            switch state {
                case .ready: connect()
                case .failed(let err): print(err);exit(5)
                default:break
            }
        }
        listener?.start(queue:.main)
        DispatchQueue.main.asyncAfter(deadline:.now()+8){print("Timeout");exit(2)}
        dispatchMain()
    }
}
