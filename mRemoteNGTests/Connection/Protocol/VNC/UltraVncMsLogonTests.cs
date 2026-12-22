using System;
using System.Buffers.Binary;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using mRemoteNG.Config;
using mRemoteNG.Config.Serializers.ConnectionSerializers.Xml;
using mRemoteNG.Connection;
using mRemoteNG.Connection.Protocol.ARD;
using mRemoteNG.Connection.Protocol.VNC;
using mRemoteNG.Security;
using mRemoteNG.Security.SymmetricEncryption;
using mRemoteNG.Tree;
using mRemoteNG.Tree.Root;
using NUnit.Framework;
using Org.BouncyCastle.Math.EC.Rfc7748;
using MrngProtocolType = mRemoteNG.Connection.Protocol.ProtocolType;
using TextEncoding = System.Text.Encoding;

namespace mRemoteNGTests.Connection.Protocol.VNC
{
    [TestFixture]
    [SupportedOSPlatform("windows")]
    public class UltraVncMsLogonTests
    {
        static UltraVncMsLogonTests()
        {
            TextEncoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        }

        private static TextEncoding Win1252Strict =>
            TextEncoding.GetEncoding(1252, EncoderFallback.ExceptionFallback, DecoderFallback.ReplacementFallback);

        [Test]
        public void DeriveMsLogonIVKeyMaterial_MatchesIndependentBlake2bVectors()
        {
            byte[] sharedSecret = Convert.FromHexString("4a5d9d5ba4ce2de1728e3bf480350f25e07e21c947d19e3376f09b3c1e161742");
            byte[] key = new byte[32];
            byte[] userNonce = new byte[24];
            byte[] passNonce = new byte[24];

            UltraVncMsLogonAuthenticator.DeriveMsLogonIVKeyMaterial(sharedSecret, key, userNonce, passNonce);

            Assert.That(
                Convert.ToHexStringLower(key),
                Is.EqualTo("ac9ec4fa3709b115873a9ee942bc671d5ee7d293add0e83226a85c667949586f"));
            Assert.That(
                Convert.ToHexStringLower(userNonce),
                Is.EqualTo("b9302371490801cff386858916a1e76c51d2c2d290f1c88e"));
            Assert.That(
                Convert.ToHexStringLower(passNonce),
                Is.EqualTo("ef7aa7949b1ee9648da91d052623088d7a8cce9d4579be73"));
            Assert.That(userNonce, Is.Not.EqualTo(passNonce));
        }

        [Test]
        public void BuildMsLogonIVAndIIIPayloads_MatchRfc7748AndPinnedCiphertextDigests()
        {
            // RFC 7748 section 6.1 Alice private key & Bob public key -> shared secret 4a5d9d5b...
            byte[] clientSk = Convert.FromHexString("77076d0a7318a57d3c16c17251b26645df4c2f87ebc0992ab177fba51db92c2a");
            byte[] serverPk = Convert.FromHexString("de9edb7d7b7dc1b4d35b61c2ece435373f8343c85b78674dadfc7e146f882b4f");
            byte[] expectedClientPk = Convert.FromHexString("8520f0098930a754748b7ddcb43ef75a0dbf3a0d26381af4eba4a98eaa9b4e6a");

            byte[] zeroUser = new byte[256];
            byte[] zeroPass = new byte[64];

            byte[] ivPayload = UltraVncMsLogonAuthenticator.BuildMsLogonIVClientPayload(serverPk, clientSk, zeroUser, zeroPass);
            Assert.That(ivPayload.Length, Is.EqualTo(384));
            Assert.That(ivPayload.AsSpan(0, 32).ToArray(), Is.EqualTo(expectedClientPk));
            Assert.That(
                Convert.ToHexStringLower(SHA256.HashData(ivPayload.AsSpan(32, 272))),
                Is.EqualTo("c49d86ac158ef89c5e538a3664403f1733dc21801554c0b049ec8139bc4d8b1d"));
            Assert.That(
                Convert.ToHexStringLower(SHA256.HashData(ivPayload.AsSpan(304, 80))),
                Is.EqualTo("c00c2f2cca7b7e5ae85a4d221df6821631cc6c8febb06d5c73be0b049109018e"));

            byte[] iiiPayload = UltraVncMsLogonAuthenticator.BuildMsLogonIIIClientPayload(serverPk, clientSk, zeroUser, zeroPass);
            Assert.That(iiiPayload.Length, Is.EqualTo(352));
            Assert.That(iiiPayload.AsSpan(0, 32).ToArray(), Is.EqualTo(expectedClientPk));
            Assert.That(
                Convert.ToHexStringLower(SHA256.HashData(iiiPayload.AsSpan(32, 256))),
                Is.EqualTo("3ba1ccd6c8fe815b7136cad33d5e719d3c0392e2fbd889c76965d17f0fcfd819"));
            Assert.That(
                Convert.ToHexStringLower(SHA256.HashData(iiiPayload.AsSpan(288, 64))),
                Is.EqualTo("c3c07f5f52aebf0326c96f69a623f5c913b92c743b5413a83023405968f87897"));
        }

        [Test]
        public void VncDesHelper_MsLogonCbc_UsesBitReversedKeyAndUnreversedInitialIv()
        {
            // FIPS 81 / NIST standard DES known-answer vector:
            // Standard DES key = 0123456789ABCDEF, block = 4E6F772069732074 ("Now is t") => 3FA40E8A984D4815.
            // Because UltraVNC reverses bits per key byte, passing rawKey = ReverseBits(0123456789ABCDEF)
            // = 80C4A2E691D5B3F7 yields effective DES key 0123456789ABCDEF and unreversed initial IV 80C4A2E691D5B3F7.
            byte[] rawKey = Convert.FromHexString("80C4A2E691D5B3F7");
            byte[] fipsBlock = Convert.FromHexString("4E6F772069732074");
            byte[] expectedFipsCipher = Convert.FromHexString("3FA40E8A984D4815");

            byte[] plain = new byte[16];
            for (int i = 0; i < 8; i++)
            {
                plain[i] = (byte)(fipsBlock[i] ^ rawKey[i]);             // P0 XOR rawKey (unreversed IV) == fipsBlock
                plain[8 + i] = (byte)(fipsBlock[i] ^ expectedFipsCipher[i]); // P1 XOR C0 == fipsBlock
            }

            byte[] cipher = VncDesHelper.EncryptMsLogonCbc(rawKey, plain);
            Assert.That(cipher.Length, Is.EqualTo(16));
            Assert.That(cipher.AsSpan(0, 8).ToArray(), Is.EqualTo(expectedFipsCipher));
            Assert.That(cipher.AsSpan(8, 8).ToArray(), Is.EqualTo(expectedFipsCipher));

            byte[] decrypted = VncDesHelper.DecryptMsLogonCbc(rawKey, cipher);
            Assert.That(decrypted, Is.EqualTo(plain));
        }

        [Test]
        public void X25519LowOrderPublicKeys_AreRejectedInBothMsLogonIVAndIII()
        {
            byte[] clientSk = new byte[32];
            RandomNumberGenerator.Fill(clientSk);
            byte[] user = new byte[256];
            byte[] pass = new byte[64];

            byte[] allZeroPk = new byte[32];
            byte[] orderTwoPk = new byte[32];
            orderTwoPk[0] = 1;

            Assert.Throws<VncAuthenticationException>(() =>
                UltraVncMsLogonAuthenticator.BuildMsLogonIVClientPayload(allZeroPk, clientSk, user, pass));
            Assert.Throws<VncAuthenticationException>(() =>
                UltraVncMsLogonAuthenticator.BuildMsLogonIVClientPayload(orderTwoPk, clientSk, user, pass));
            Assert.Throws<VncAuthenticationException>(() =>
                UltraVncMsLogonAuthenticator.BuildMsLogonIIIClientPayload(allZeroPk, clientSk, user, pass));
            Assert.Throws<VncAuthenticationException>(() =>
                UltraVncMsLogonAuthenticator.BuildMsLogonIIIClientPayload(orderTwoPk, clientSk, user, pass));
        }

        [Test]
        public void BuildCredentialBuffers_EnforcesDomainFormattingBoundsAndStrictAnsi()
        {
            UltraVncMsLogonAuthenticator.BuildCredentialBuffers(
                "CONTOSO",
                "alice",
                "S3cret!Pass",
                Win1252Strict,
                out byte[] userBuf,
                out byte[] passBuf);

            Assert.That(userBuf.Length, Is.EqualTo(256));
            Assert.That(passBuf.Length, Is.EqualTo(64));
            Assert.That(ReadNullTerminatedAnsi(userBuf), Is.EqualTo("CONTOSO\\alice"));
            Assert.That(ReadNullTerminatedAnsi(passBuf), Is.EqualTo("S3cret!Pass"));

            // Matching domain prefix is not doubled
            UltraVncMsLogonAuthenticator.BuildCredentialBuffers(
                "contoso",
                "CONTOSO\\alice",
                "pw",
                Win1252Strict,
                out byte[] dedupUser,
                out _);
            Assert.That(ReadNullTerminatedAnsi(dedupUser), Is.EqualTo("CONTOSO\\alice"));

            // UPN without separate Domain is preserved
            UltraVncMsLogonAuthenticator.BuildCredentialBuffers(
                "",
                "alice@contoso.example",
                "pw",
                Win1252Strict,
                out byte[] upnUser,
                out _);
            Assert.That(ReadNullTerminatedAnsi(upnUser), Is.EqualTo("alice@contoso.example"));

            // Conflicting Domain + DOMAIN\user or UPN must fail rather than mangle
            Assert.Throws<VncAuthenticationException>(() =>
                UltraVncMsLogonAuthenticator.BuildCredentialBuffers("OTHER", "CONTOSO\\alice", "pw", Win1252Strict, out _, out _));
            Assert.Throws<VncAuthenticationException>(() =>
                UltraVncMsLogonAuthenticator.BuildCredentialBuffers("CONTOSO", "alice@contoso.example", "pw", Win1252Strict, out _, out _));

            // Exact max boundary: 254 user bytes + 63 password bytes succeed, leaving trailing NULs
            UltraVncMsLogonAuthenticator.BuildCredentialBuffers(
                null,
                new string('u', 254),
                new string('p', 63),
                Win1252Strict,
                out byte[] maxUser,
                out byte[] maxPass);
            Assert.That(maxUser[254], Is.EqualTo(0));
            Assert.That(maxUser[255], Is.EqualTo(0));
            Assert.That(maxPass[63], Is.EqualTo(0));

            // 255 user bytes and 64 password bytes are rejected (never truncated)
            Assert.Throws<VncAuthenticationException>(() =>
                UltraVncMsLogonAuthenticator.BuildCredentialBuffers(null, new string('u', 255), "pw", Win1252Strict, out _, out _));
            Assert.Throws<VncAuthenticationException>(() =>
                UltraVncMsLogonAuthenticator.BuildCredentialBuffers(null, "user", new string('p', 64), Win1252Strict, out _, out _));

            // Embedded NULs and unmappable Unicode characters are rejected
            Assert.Throws<VncAuthenticationException>(() =>
                UltraVncMsLogonAuthenticator.BuildCredentialBuffers(null, "al\0ice", "pw", Win1252Strict, out _, out _));
            Assert.Throws<VncAuthenticationException>(() =>
                UltraVncMsLogonAuthenticator.BuildCredentialBuffers(null, "alice", "p\0w", Win1252Strict, out _, out _));
            Assert.Throws<VncAuthenticationException>(() =>
                UltraVncMsLogonAuthenticator.BuildCredentialBuffers(null, "user\u4E2D", "pw", Win1252Strict, out _, out _));
            Assert.Throws<VncAuthenticationException>(() =>
                UltraVncMsLogonAuthenticator.BuildCredentialBuffers(null, "user", "pw\u4E2D", Win1252Strict, out _, out _));
        }

        [TestCase(new byte[] { 17, 0x75, 0x77, 0x76 }, TestName = "Handshake_ModernUltraVncOffer_SelectsMsLogonIV")]
        [TestCase(new byte[] { 0x76, 0x77 }, TestName = "Handshake_ReversedIIIAndIV_StillSelectsMsLogonIV")]
        public async Task PerformHandshake_MsLogonIV_AuthenticatesAndRoundTripsCredentials(byte[] serverOfferedTypes)
        {
            string decryptedUser = string.Empty;
            string decryptedPass = string.Empty;
            byte selectedByClient = 0;

            VncHandshakeOutcome outcome = await RunLoopbackHandshakeAsync(
                serverHandler: stream =>
                {
                    WriteAscii(stream, "RFB 003.008\n");
                    Assert.That(ReadAscii(stream, 12), Is.EqualTo("RFB 003.008\n"));

                    stream.WriteByte((byte)serverOfferedTypes.Length);
                    stream.Write(serverOfferedTypes, 0, serverOfferedTypes.Length);
                    stream.Flush();

                    selectedByClient = ReadByteExact(stream);
                    Assert.That(selectedByClient, Is.EqualTo(UltraVncMsLogonAuthenticator.SecurityTypeMsLogonIV));

                    (decryptedUser, decryptedPass) = ServerReceiveMsLogonIV(stream);
                    WriteUInt32BE(stream, UltraVncMsLogonAuthenticator.AuthResultOk);
                },
                clientRunner: stream => UltraVncMsLogonAuthenticator.PerformHandshake(
                    stream,
                    ProtocolVNC.AuthMode.AuthWin,
                    domain: "LABDOM",
                    username: "vnctester",
                    getPassword: () => "Ultra#2026!Iv",
                    noCredentialsForced: false,
                    ansiEncoding: Win1252Strict));

            Assert.That(outcome.NegotiatedMinorVersion, Is.EqualTo(8));
            Assert.That(outcome.AuthKind, Is.EqualTo(VncNegotiatedAuthKind.UltraVncMsLogonIV));
            Assert.That(selectedByClient, Is.EqualTo(0x77));
            Assert.That(decryptedUser, Is.EqualTo("LABDOM\\vnctester"));
            Assert.That(decryptedPass, Is.EqualTo("Ultra#2026!Iv"));
        }

        [Test]
        public async Task PerformHandshake_MsLogonIIIOnlyOffer_AuthenticatesWithDesCbc()
        {
            string decryptedUser = string.Empty;
            string decryptedPass = string.Empty;

            VncHandshakeOutcome outcome = await RunLoopbackHandshakeAsync(
                serverHandler: stream =>
                {
                    WriteAscii(stream, "RFB 003.008\n");
                    Assert.That(ReadAscii(stream, 12), Is.EqualTo("RFB 003.008\n"));

                    byte[] types = [0x76];
                    stream.WriteByte(1);
                    stream.Write(types, 0, 1);
                    stream.Flush();

                    Assert.That(ReadByteExact(stream), Is.EqualTo(UltraVncMsLogonAuthenticator.SecurityTypeMsLogonIII));
                    (decryptedUser, decryptedPass) = ServerReceiveMsLogonIII(stream);
                    WriteUInt32BE(stream, UltraVncMsLogonAuthenticator.AuthResultOk);
                },
                clientRunner: stream => UltraVncMsLogonAuthenticator.PerformHandshake(
                    stream,
                    ProtocolVNC.AuthMode.AuthWin,
                    domain: ".",
                    username: "localadmin",
                    getPassword: () => "Fallback#III99",
                    noCredentialsForced: false,
                    ansiEncoding: Win1252Strict));

            Assert.That(outcome.NegotiatedMinorVersion, Is.EqualTo(8));
            Assert.That(outcome.AuthKind, Is.EqualTo(VncNegotiatedAuthKind.UltraVncMsLogonIII));
            Assert.That(decryptedUser, Is.EqualTo(".\\localadmin"));
            Assert.That(decryptedPass, Is.EqualTo("Fallback#III99"));
        }

        [Test]
        public async Task PerformHandshake_UltraVncCapabilityContinuation_SucceedsInTwoRoundsAndRejectsLoop()
        {
            string decryptedUser = string.Empty;
            VncHandshakeOutcome outcome = await RunLoopbackHandshakeAsync(
                serverHandler: stream =>
                {
                    WriteAscii(stream, "RFB 003.018\n");
                    Assert.That(ReadAscii(stream, 12), Is.EqualTo("RFB 003.008\n"));

                    // Round 0: offer rfbUltraVNC (17)
                    stream.Write([1, 17]);
                    stream.Flush();
                    Assert.That(ReadByteExact(stream), Is.EqualTo(17));
                    WriteUInt32BE(stream, UltraVncMsLogonAuthenticator.AuthResultContinue);

                    // Round 1: offer MS-Logon IV
                    stream.Write([2, 0x76, 0x77]);
                    stream.Flush();
                    Assert.That(ReadByteExact(stream), Is.EqualTo(0x77));
                    (decryptedUser, _) = ServerReceiveMsLogonIV(stream);
                    WriteUInt32BE(stream, UltraVncMsLogonAuthenticator.AuthResultOk);
                },
                clientRunner: stream => UltraVncMsLogonAuthenticator.PerformHandshake(
                    stream,
                    ProtocolVNC.AuthMode.AuthWin,
                    domain: null,
                    username: "contuser",
                    getPassword: () => "ContPass!1",
                    noCredentialsForced: false,
                    ansiEncoding: Win1252Strict));

            Assert.That(outcome.AuthKind, Is.EqualTo(VncNegotiatedAuthKind.UltraVncMsLogonIV));
            Assert.That(decryptedUser, Is.EqualTo("contuser"));

            // Repeated 17 -> Continue loop must be rejected after round 0
            VncAuthenticationException? loopEx = null;
            try
            {
                await RunLoopbackHandshakeAsync(
                    serverHandler: stream =>
                    {
                        WriteAscii(stream, "RFB 003.008\n");
                        _ = ReadAscii(stream, 12);
                        stream.Write([1, 17]);
                        stream.Flush();
                        _ = ReadByteExact(stream);
                        WriteUInt32BE(stream, UltraVncMsLogonAuthenticator.AuthResultContinue);
                        stream.Write([1, 17]);
                        stream.Flush();
                    },
                    clientRunner: stream => UltraVncMsLogonAuthenticator.PerformHandshake(
                        stream,
                        ProtocolVNC.AuthMode.AuthWin,
                        domain: null,
                        username: "contuser",
                        getPassword: () => "ContPass!1",
                        noCredentialsForced: false,
                        ansiEncoding: Win1252Strict));
            }
            catch (VncAuthenticationException ex)
            {
                loopEx = ex;
            }

            Assert.That(loopEx, Is.Not.Null);
        }

        [TestCase((byte)0x70, TestName = "Handshake_RefusesLegacyMsLogonI_BeforeCredentialAccess")]
        [TestCase((byte)0x71, TestName = "Handshake_RefusesLegacyMsLogonII_BeforeCredentialAccess")]
        public async Task PerformHandshake_RefusesLegacyMsLogonIAndII_WithoutAcquiringOrSendingCredentials(byte legacyType)
        {
            int credentialAccessCount = 0;
            int extraClientBytesAfterBanner = -1;
            VncAuthenticationException? ex = null;

            try
            {
                await RunLoopbackHandshakeAsync(
                    serverHandler: stream =>
                    {
                        WriteAscii(stream, "RFB 003.008\n");
                        _ = ReadAscii(stream, 12);
                        stream.Write([1, legacyType]);
                        stream.Flush();

                        byte[] probe = new byte[1];
                        extraClientBytesAfterBanner = stream.Read(probe, 0, 1);
                    },
                    clientRunner: stream => UltraVncMsLogonAuthenticator.PerformHandshake(
                        stream,
                        ProtocolVNC.AuthMode.AuthWin,
                        getWindowsCredentials: () =>
                        {
                            credentialAccessCount++;
                            return ("DOM", "user", "secret");
                        },
                        getVncPassword: () => "unused"));
            }
            catch (VncAuthenticationException caught)
            {
                ex = caught;
            }

            Assert.That(ex, Is.Not.Null);
            Assert.That(ex!.Message, Does.Contain("MS-Logon I/II"));
            Assert.That(ex.IsTerminalAuthFailure, Is.True);
            Assert.That(credentialAccessCount, Is.EqualTo(0));
            Assert.That(extraClientBytesAfterBanner, Is.EqualTo(0));
        }

        [Test]
        public async Task PerformHandshake_RefusesPre37LegacyMsLogonII_WithoutAcquiringCredentials()
        {
            int credentialAccessCount = 0;
            VncAuthenticationException? ex = null;

            try
            {
                await RunLoopbackHandshakeAsync(
                    serverHandler: stream =>
                    {
                        WriteAscii(stream, "RFB 003.004\n");
                        Assert.That(ReadAscii(stream, 12), Is.EqualTo("RFB 003.003\n"));
                        WriteUInt32BE(stream, UltraVncMsLogonAuthenticator.LegacySecurityTypeMsLogonII);
                    },
                    clientRunner: stream => UltraVncMsLogonAuthenticator.PerformHandshake(
                        stream,
                        ProtocolVNC.AuthMode.AuthWin,
                        getWindowsCredentials: () =>
                        {
                            credentialAccessCount++;
                            return ("DOM", "user", "secret");
                        },
                        getVncPassword: () => "unused"));
            }
            catch (VncAuthenticationException caught)
            {
                ex = caught;
            }

            Assert.That(ex, Is.Not.Null);
            Assert.That(ex!.Message, Does.Contain("MS-Logon I/II"));
            Assert.That(credentialAccessCount, Is.EqualTo(0));
        }

        [Test]
        public async Task PerformHandshake_EnforcesStrictModeSeparationBetweenAuthWinAndAuthVnc()
        {
            int winCredCalls = 0;
            VncAuthenticationException? downgradeEx = null;
            // AuthWin must refuse downgrade to standard VncAuth (2) or None (1)
            try
            {
                await RunLoopbackHandshakeAsync(
                    serverHandler: stream =>
                    {
                        WriteAscii(stream, "RFB 003.008\n");
                        _ = ReadAscii(stream, 12);
                        stream.Write([2, 1, 2]);
                        stream.Flush();
                    },
                    clientRunner: stream => UltraVncMsLogonAuthenticator.PerformHandshake(
                        stream,
                        ProtocolVNC.AuthMode.AuthWin,
                        getWindowsCredentials: () =>
                        {
                            winCredCalls++;
                            return ("DOM", "admin", "WinSecret!");
                        },
                        getVncPassword: () => "unused"));
            }
            catch (VncAuthenticationException caught)
            {
                downgradeEx = caught;
            }
            Assert.That(downgradeEx, Is.Not.Null);
            Assert.That(downgradeEx!.Message, Does.Contain("Refusing to send Windows credentials"));
            Assert.That(winCredCalls, Is.EqualTo(0));

            // AuthVNC against MS-Logon server must give clear mode-mismatch advice
            int vncPassCalls = 0;
            VncAuthenticationException? mismatchEx = null;
            try
            {
                await RunLoopbackHandshakeAsync(
                    serverHandler: stream =>
                    {
                        WriteAscii(stream, "RFB 003.008\n");
                        _ = ReadAscii(stream, 12);
                        stream.Write([3, 17, 0x77, 0x76]);
                        stream.Flush();
                    },
                    clientRunner: stream => UltraVncMsLogonAuthenticator.PerformHandshake(
                        stream,
                        ProtocolVNC.AuthMode.AuthVNC,
                        getWindowsCredentials: () => (null, null, null),
                        getVncPassword: () =>
                        {
                            vncPassCalls++;
                            return "VncSecret";
                        }));
            }
            catch (VncAuthenticationException caught)
            {
                mismatchEx = caught;
            }
            Assert.That(mismatchEx, Is.Not.Null);
            Assert.That(mismatchEx!.Message, Does.Contain("Set 'Authentication mode' to 'Windows'"));
            Assert.That(vncPassCalls, Is.EqualTo(0));
        }

        [TestCase(0u, true)]
        [TestCase(4095u, true)]
        [TestCase(4096u, false)]
        [TestCase(0xFFFFFFFFu, false)]
        public void ReadBoundedFailureReason_Enforces4095ByteCeiling(uint length, bool shouldSucceed)
        {
            using var ms = new MemoryStream();
            Span<byte> lenBytes = stackalloc byte[4];
            BinaryPrimitives.WriteUInt32BigEndian(lenBytes, length);
            ms.Write(lenBytes);
            if (shouldSucceed && length > 0)
            {
                byte[] payload = TextEncoding.ASCII.GetBytes(new string('A', (int)length));
                ms.Write(payload, 0, payload.Length);
            }
            ms.Position = 0;

            if (shouldSucceed)
            {
                string reason = UltraVncMsLogonAuthenticator.ReadBoundedFailureReason(ms);
                Assert.That(reason, Is.Not.Empty);
            }
            else
            {
                Assert.Throws<VncAuthenticationException>(() =>
                    UltraVncMsLogonAuthenticator.ReadBoundedFailureReason(ms));
            }
        }

        [Test]
        public async Task PerformHandshake_ClassicVnc38AndWeakKeyPassword_StillSucceeds()
        {
            byte[] serverChallenge = new byte[16];
            RandomNumberGenerator.Fill(serverChallenge);
            byte[]? clientResponse = null;

            VncHandshakeOutcome outcome = await RunLoopbackHandshakeAsync(
                serverHandler: stream =>
                {
                    WriteAscii(stream, "RFB 003.008\n");
                    Assert.That(ReadAscii(stream, 12), Is.EqualTo("RFB 003.008\n"));
                    stream.Write([1, 2]);
                    stream.Flush();
                    Assert.That(ReadByteExact(stream), Is.EqualTo(2));
                    stream.Write(serverChallenge, 0, 16);
                    stream.Flush();
                    clientResponse = ReadBytesExact(stream, 16);
                    WriteUInt32BE(stream, UltraVncMsLogonAuthenticator.AuthResultOk);
                },
                clientRunner: stream => UltraVncMsLogonAuthenticator.PerformHandshake(
                    stream,
                    ProtocolVNC.AuthMode.AuthVNC,
                    domain: null,
                    username: null,
                    getPassword: () => string.Empty, // Empty password => all-zero DES weak key (#54)
                    noCredentialsForced: false));

            Assert.That(outcome.NegotiatedMinorVersion, Is.EqualTo(8));
            Assert.That(outcome.AuthKind, Is.EqualTo(VncNegotiatedAuthKind.ClassicVncDes));
            Assert.That(clientResponse, Is.EqualTo(VncDesHelper.EncryptChallenge(string.Empty, serverChallenge)));
        }

        [Test]
        public void XmlSerializationAndProtocolArdSeparation_PreserveVncAuthMode()
        {
            var treeModel = new ConnectionTreeModel();
            var root = new RootNodeInfo(RootNodeType.Connection);
            var vncConn = new ConnectionInfo
            {
                Name = "UVNC-Win",
                Protocol = MrngProtocolType.VNC,
                Hostname = "192.168.56.10",
                Port = 5900,
                VNCAuthMode = ProtocolVNC.AuthMode.AuthWin,
                Username = "Administrator",
                Domain = "WORKGROUP",
            };
            root.AddChild(vncConn);
            treeModel.AddRootNode(root);

            var cryptographyProvider = new AeadCryptographyProvider { KeyDerivationIterations = 1000 };
            var nodeSerializer = new XmlConnectionNodeSerializer28(
                cryptographyProvider,
                root.PasswordString.ConvertToSecureString(),
                new SaveFilter());
            var treeSerializer = new XmlConnectionsSerializer(cryptographyProvider, nodeSerializer);
            string xml = treeSerializer.Serialize(root);

            var deserializer = new XmlConnectionsDeserializer();
            ConnectionTreeModel reloaded = deserializer.Deserialize(xml);
            var reloadedConn = (ConnectionInfo)reloaded.RootNodes[0].Children[0];

            Assert.That(reloadedConn.Protocol, Is.EqualTo(MrngProtocolType.VNC));
            Assert.That(reloadedConn.VNCAuthMode, Is.EqualTo(ProtocolVNC.AuthMode.AuthWin));
            Assert.That(reloadedConn.Username, Is.EqualTo("Administrator"));
            Assert.That(reloadedConn.Domain, Is.EqualTo("WORKGROUP"));

            using var vncProto = new ProtocolVNC();
            Assert.That(vncProto.ResolveEffectiveAuthMode(reloadedConn), Is.EqualTo(ProtocolVNC.AuthMode.AuthWin));

            using var ardProto = new ProtocolARD();
            Assert.That(ardProto.ResolveEffectiveAuthMode(reloadedConn), Is.EqualTo(ProtocolVNC.AuthMode.AuthVNC));
        }

        private static (string User, string Pass) ServerReceiveMsLogonIV(Stream stream)
        {
            byte[] serverSk = new byte[32];
            byte[] serverPk = new byte[32];
            RandomNumberGenerator.Fill(serverSk);
            X25519.GeneratePublicKey(serverSk, 0, serverPk, 0);

            stream.Write(serverPk, 0, 32);
            stream.Flush();

            byte[] payload = ReadBytesExact(stream, 384);
            byte[] clientPk = payload.AsSpan(0, 32).ToArray();
            byte[] shared = new byte[32];
            Assert.That(X25519.CalculateAgreement(serverSk, 0, clientPk, 0, shared, 0), Is.True);

            byte[] encKey = new byte[32];
            byte[] userNonce = new byte[24];
            byte[] passNonce = new byte[24];
            UltraVncMsLogonAuthenticator.DeriveMsLogonIVKeyMaterial(shared, encKey, userNonce, passNonce);

            byte[] userPlain = UltraVncMsLogonAuthenticator.DecryptXChaCha20Poly1305ForTest(encKey, userNonce, payload.AsSpan(32, 272));
            byte[] passPlain = UltraVncMsLogonAuthenticator.DecryptXChaCha20Poly1305ForTest(encKey, passNonce, payload.AsSpan(304, 80));
            return (ReadNullTerminatedAnsi(userPlain), ReadNullTerminatedAnsi(passPlain));
        }

        private static (string User, string Pass) ServerReceiveMsLogonIII(Stream stream)
        {
            byte[] serverSk = new byte[32];
            byte[] serverPk = new byte[32];
            RandomNumberGenerator.Fill(serverSk);
            X25519.GeneratePublicKey(serverSk, 0, serverPk, 0);

            stream.Write(serverPk, 0, 32);
            stream.Flush();

            byte[] payload = ReadBytesExact(stream, 352);
            byte[] clientPk = payload.AsSpan(0, 32).ToArray();
            byte[] shared = new byte[32];
            Assert.That(X25519.CalculateAgreement(serverSk, 0, clientPk, 0, shared, 0), Is.True);

            byte[] digest = SHA256.HashData(shared);
            byte[] userPlain = VncDesHelper.DecryptMsLogonCbc(digest.AsSpan(0, 8), payload.AsSpan(32, 256));
            byte[] passPlain = VncDesHelper.DecryptMsLogonCbc(digest.AsSpan(0, 8), payload.AsSpan(288, 64));
            return (ReadNullTerminatedAnsi(userPlain), ReadNullTerminatedAnsi(passPlain));
        }

        private static async Task<VncHandshakeOutcome> RunLoopbackHandshakeAsync(
            Action<NetworkStream> serverHandler,
            Func<NetworkStream, VncHandshakeOutcome> clientRunner)
        {
            using var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start(1);
            int port = ((IPEndPoint)listener.LocalEndpoint).Port;

            Task serverTask = Task.Run(() =>
            {
                using TcpClient accepted = listener.AcceptTcpClient();
                accepted.ReceiveTimeout = 5000;
                accepted.SendTimeout = 5000;
                using NetworkStream serverStream = accepted.GetStream();
                serverHandler(serverStream);
            });

            using var client = new TcpClient();
            client.ReceiveTimeout = 5000;
            client.SendTimeout = 5000;
            await client.ConnectAsync(IPAddress.Loopback, port);
            VncHandshakeOutcome outcome;
            await using (NetworkStream clientStream = client.GetStream())
            {
                outcome = clientRunner(clientStream);
            }

            await serverTask;
            return outcome;
        }

        private static string ReadNullTerminatedAnsi(byte[] buffer)
        {
            int nul = Array.IndexOf(buffer, (byte)0);
            int len = nul >= 0 ? nul : buffer.Length;
            return Win1252Strict.GetString(buffer, 0, len);
        }

        private static void WriteAscii(Stream stream, string text)
        {
            byte[] bytes = TextEncoding.ASCII.GetBytes(text);
            stream.Write(bytes, 0, bytes.Length);
            stream.Flush();
        }

        private static string ReadAscii(Stream stream, int count)
        {
            return TextEncoding.ASCII.GetString(ReadBytesExact(stream, count));
        }

        private static byte ReadByteExact(Stream stream)
        {
            return ReadBytesExact(stream, 1)[0];
        }

        private static byte[] ReadBytesExact(Stream stream, int count)
        {
            byte[] buf = new byte[count];
            int total = 0;
            while (total < count)
            {
                int r = stream.Read(buf, total, count - total);
                if (r <= 0)
                    throw new EndOfStreamException();
                total += r;
            }
            return buf;
        }

        private static void WriteUInt32BE(Stream stream, uint value)
        {
            Span<byte> buf = stackalloc byte[4];
            BinaryPrimitives.WriteUInt32BigEndian(buf, value);
            stream.Write(buf);
            stream.Flush();
        }
    }
}
