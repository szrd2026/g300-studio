// G300 local transport. Its only network target is the selected camera.
// Stdin and stdout carry length-prefixed IPv4 packets to the Npcap owner.
package main

import (
	"bufio"
	"context"
	"encoding/binary"
	"fmt"
	"io"
	"net"
	"net/netip"
	"os"
	"sync"
	"time"

	"github.com/noisysockets/netstack/pkg/buffer"
	"github.com/noisysockets/netstack/pkg/tcpip"
	"github.com/noisysockets/netstack/pkg/tcpip/adapters/gonet"
	"github.com/noisysockets/netstack/pkg/tcpip/header"
	"github.com/noisysockets/netstack/pkg/tcpip/link/channel"
	"github.com/noisysockets/netstack/pkg/tcpip/network/ipv4"
	"github.com/noisysockets/netstack/pkg/tcpip/stack"
	"github.com/noisysockets/netstack/pkg/tcpip/transport/tcp"
)

func fail(err any) {
	fmt.Fprintln(os.Stderr, "ERROR", err)
	os.Exit(1)
}

func forward(s *stack.Stack, target tcpip.Address, port uint16, local *net.TCPConn) {
	defer local.Close()
	if port == 40000 {
		// The SDK binds local port 50000 before opening this connection.
		// Only then can the video listener use that port on our loopback IP.
		local.SetLinger(0)
		video, err := listen(s, local.LocalAddr().(*net.TCPAddr).IP, target, 50000)
		if err != nil {
			fmt.Fprintln(os.Stderr, "DIAL", 50000, err)
			return
		}
		defer video.Close()
	}
	ctx, cancel := context.WithTimeout(context.Background(), 4*time.Second)
	defer cancel()
	remote, err := gonet.DialContextTCP(ctx, s, tcpip.FullAddress{NIC: 1, Addr: target, Port: port}, ipv4.ProtocolNumber)
	if err != nil {
		fmt.Fprintln(os.Stderr, "DIAL", port, err)
		return
	}
	defer remote.Close()
	fmt.Fprintln(os.Stderr, "OPEN", port)
	var wg sync.WaitGroup
	wg.Add(1)
	go func() {
		defer wg.Done()
		io.Copy(remote, local)
		// The SDK reuses a fixed source port. A normal local half-close
		// would prevent the next preview until Windows leaves TIME_WAIT.
		if port == 40000 {
			local.Close()
		}
		remote.CloseWrite()
		remote.SetReadDeadline(time.Now().Add(3 * time.Second))
	}()
	n, _ := io.Copy(local, remote)
	local.CloseWrite()
	local.SetReadDeadline(time.Now().Add(500 * time.Millisecond))
	wg.Wait()
	fmt.Fprintln(os.Stderr, "CLOSED", port, n)
}

func listen(s *stack.Stack, bind net.IP, target tcpip.Address, port uint16) (*net.TCPListener, error) {
	ln, err := net.ListenTCP("tcp4", &net.TCPAddr{IP: bind, Port: int(port)})
	if err != nil {
		return nil, err
	}
	go func() {
		for {
			conn, err := ln.AcceptTCP()
			if err != nil {
				return
			}
			go forward(s, target, port, conn)
		}
	}()
	return ln, nil
}

func main() {
	if len(os.Args) != 4 {
		fail("expected local, camera and loopback IPv4 addresses")
	}
	local := netip.MustParseAddr(os.Args[1])
	camera := netip.MustParseAddr(os.Args[2])
	bind := netip.MustParseAddr(os.Args[3])
	if !local.Is4() || !camera.Is4() || !bind.Is4() || !bind.IsLoopback() {
		fail("invalid IPv4 addresses")
	}
	target := tcpip.AddrFrom4(camera.As4())
	s := stack.New(stack.Options{NetworkProtocols: []stack.NetworkProtocolFactory{ipv4.NewProtocol},
		TransportProtocols: []stack.TransportProtocolFactory{tcp.NewProtocol}})
	ep := channel.New(1024, 1500, "")
	if err := s.CreateNIC(1, ep); err != nil {
		fail(err)
	}
	addr := tcpip.ProtocolAddress{Protocol: ipv4.ProtocolNumber, AddressWithPrefix: tcpip.AddrFrom4(local.As4()).WithPrefix()}
	if err := s.AddProtocolAddress(1, addr, stack.AddressProperties{}); err != nil {
		fail(err)
	}
	s.SetRouteTable([]tcpip.Route{{Destination: header.IPv4EmptySubnet, NIC: 1}})
	go func() {
		for {
			p := ep.ReadContext(context.Background())
			if p == nil {
				return
			}
			data := make([]byte, 2, p.Size()+2)
			binary.BigEndian.PutUint16(data, uint16(p.Size()))
			for _, part := range p.AsSlices() {
				data = append(data, part...)
			}
			p.DecRef()
			if _, err := os.Stdout.Write(data); err != nil {
				os.Exit(0)
			}
		}
	}()
	for _, port := range []uint16{30000, 40000} {
		if _, err := listen(s, bind.AsSlice(), target, port); err != nil {
			fail(err)
		}
	}
	fmt.Fprintln(os.Stderr, "READY")
	r := bufio.NewReaderSize(os.Stdin, 65536)
	var prefix [2]byte
	for {
		if _, err := io.ReadFull(r, prefix[:]); err != nil {
			return
		}
		size := binary.BigEndian.Uint16(prefix[:])
		if size < 20 || size > 1500 {
			fail("invalid packet length")
		}
		b := make([]byte, size)
		if _, err := io.ReadFull(r, b); err != nil {
			return
		}
		if b[9] != 6 || netip.AddrFrom4([4]byte(b[12:16])) != camera || netip.AddrFrom4([4]byte(b[16:20])) != local {
			continue
		}
		pkt := stack.NewPacketBuffer(stack.PacketBufferOptions{Payload: buffer.MakeWithData(b)})
		ep.InjectInbound(ipv4.ProtocolNumber, pkt)
		pkt.DecRef()
	}
}
