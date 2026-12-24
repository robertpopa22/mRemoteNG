using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;
using Org.BouncyCastle.Crypto.Digests;
using Org.BouncyCastle.Crypto.Modes;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Math.EC.Rfc7748;
using Org.BouncyCastle.Security;
using TextEncoding = System.Text.Encoding;

namespace mRemoteNG.Connection.Protocol.VNC
{
    /// <summary>
    /// Authentication failure raised during VNC / UltraVNC MS-Logon negotiation.
    /// When <see cref="IsTerminalAuthFailure"/> is <see langword="true"/>, automatic
    /// background reconnect must stop rather than repeatedly submitting rejected or
    /// incompatible credentials.
    /// </summary>
    internal sealed class VncAuthenticationException : InvalidOperationException
    {
        public bool IsTerminalAuthFailure { get; }

        public VncAuthenticationException(string message, bool isTerminalAuthFailure = true)
            : base(message)
        {
            IsTerminalAuthFailure = isTerminalAuthFailure;
        }

        public VncAuthenticationException(string message, Exception innerException, bool isTerminalAuthFailure = true)
            : base(message, innerException)
        {
            IsTerminalAuthFailure = isTerminalAuthFailure;
        }
    }

    internal enum VncNegotiatedAuthKind
    {
        None,
        ClassicVncDes,
        UltraVncMsLogonIII,
        UltraVncMsLogonIV,
    }

    internal readonly struct VncHandshakeOutcome
    {
        public int NegotiatedMinorVersion { get; }
        public VncNegotiatedAuthKind AuthKind { get; }

        public VncHandshakeOutcome(int negotiatedMinorVersion, VncNegotiatedAuthKind authKind)
        {
            NegotiatedMinorVersion = negotiatedMinorVersion;
            AuthKind = authKind;
        }
    }

    /// <summary>
    /// Bounded RFB security handshake supporting standard VNC authentication
    /// (<c>None</c> = 1, <c>VncAuth</c> = 2) and modern UltraVNC Windows authentication
    /// (<c>MS-Logon IV</c> = <c>0x77</c>, <c>MS-Logon III</c> = <c>0x76</c>), while
    /// categorically refusing retired legacy <c>MS-Logon I/II</c> (<c>0x70</c>, <c>0x71</c>,
    /// <c>0xFFFFFFFA</c>) and cross-mode credential downgrades.
    /// </summary>
    [SupportedOSPlatform("windows")]
    internal static class UltraVncMsLogonAuthenticator
    {
        internal const byte SecurityTypeInvalid = 0;
        internal const byte SecurityTypeNone = 1;
        internal const byte SecurityTypeVncAuth = 2;
        internal const byte SecurityTypeUltraVnc = 17;
        internal const byte SecurityTypeUltraVncScPrompt = 0x68;
        internal const byte SecurityTypeUltraVncSessionSelect = 0x69;
        internal const byte SecurityTypeMsLogonI = 0x70;
        internal const byte SecurityTypeMsLogonII = 0x71;
        internal const byte SecurityTypeSecureVncPluginOld = 0x72;
        internal const byte SecurityTypeSecureVncPluginNew = 0x73;
        internal const byte SecurityTypeClientInitExtraMsgOld = 0x74;
        internal const byte SecurityTypeClientInitExtraMsgNew = 0x75;
        internal const byte SecurityTypeMsLogonIII = 0x76;
        internal const byte SecurityTypeMsLogonIV = 0x77;

        internal const uint LegacySecurityTypeMsLogonII = 0xFFFFFFFAu;

        internal const uint AuthResultOk = 0u;
        internal const uint AuthResultFailed = 1u;
        internal const uint AuthResultTooMany = 2u;
        internal const uint AuthResultFailedExtended = 3u;
        internal const uint AuthResultContinue = 0xFFFFFFFFu;

        internal const int MaxFailureReasonBytes = 4095;
        internal const int UserBufferBytes = 256;
        internal const int MaxEncodedUserBytes = 254; // Leaves bytes 254..255 NUL (matches UltraVNC authSSP MAXSTRING=254)
        internal const int PasswordBufferBytes = 64;
        internal const int MaxEncodedPasswordBytes = 63; // Leaves byte 63 NUL (matches UltraVNC passwd[63]='\0')
        internal const int X25519KeyBytes = 32;
        internal const int XChaChaKeyBytes = 32;
        internal const int XChaChaNonceBytes = 24;
        internal const int Poly1305TagBytes = 16;
        internal const int MsLogonIVClientPayloadBytes = X25519KeyBytes + (UserBufferBytes + Poly1305TagBytes) + (PasswordBufferBytes + Poly1305TagBytes); // 384
        internal const int MsLogonIIIClientPayloadBytes = X25519KeyBytes + UserBufferBytes + PasswordBufferBytes; // 352

        internal const string LegacyMsLogonRefusalMessage =
            "This VNC server offered legacy UltraVNC MS-Logon I/II authentication. " +
            "Legacy 31/64-bit Diffie-Hellman MS-Logon is cryptographically broken and retired by UltraVNC; " +
            "upgrade or reconfigure the server to offer MS-Logon IV (0x77) or MS-Logon III (0x76). " +
            "No Windows credentials were sent.";

        // Public MS-Logon IV domain labels. The two fields are the user name and password, in wire order.
        private static readonly byte[] MsLogon4KeyLabel = "uvnc-mslogon4-key"u8.ToArray();
        private static readonly byte[] MsLogon4FirstFieldNonceLabel = "uvnc-mslogon4-user"u8.ToArray();
        private static readonly byte[] MsLogon4SecondFieldNonceLabel = "uvnc-mslogon4-passwd"u8.ToArray();

        private static readonly TextEncoding RepeaterAndBannerAscii = TextEncoding.ASCII;

        static UltraVncMsLogonAuthenticator()
        {
            TextEncoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        }

        internal static TextEncoding GetStrictWindowsAnsiEncoding()
        {
            int codePage = CultureInfo.CurrentCulture.TextInfo.ANSICodePage;
            if (codePage <= 0)
                codePage = 1252;
            return TextEncoding.GetEncoding(codePage, EncoderFallback.ExceptionFallback, DecoderFallback.ReplacementFallback);
        }

        /// <summary>
        /// Formats and encodes <paramref name="domain"/>, <paramref name="username"/>, and
        /// <paramref name="password"/> into UltraVNC's fixed 256-byte and 64-byte zero-padded
        /// buffers using strict character validation (no truncation, no '?' substitution).
        /// </summary>
        internal static void BuildCredentialBuffers(
            string? domain,
            string? username,
            string? password,
            TextEncoding? ansiEncoding,
            out byte[] userBuffer256,
            out byte[] passwordBuffer64)
        {
            if (string.IsNullOrWhiteSpace(username))
                throw new VncAuthenticationException("VNC Windows authentication (MS-Logon) requires a non-empty Username.");

            if (string.IsNullOrEmpty(password))
                throw new VncAuthenticationException("VNC Windows authentication (MS-Logon) requires a non-empty Password.");

            string trimmedDomain = domain?.Trim() ?? string.Empty;
            if (username.Contains('\0', StringComparison.Ordinal) ||
                trimmedDomain.Contains('\0', StringComparison.Ordinal) ||
                password.Contains('\0', StringComparison.Ordinal))
            {
                throw new VncAuthenticationException("VNC Windows authentication credentials must not contain embedded NUL characters.");
            }

            string qualifiedUser = FormatDomainQualifiedUsername(trimmedDomain, username);
            TextEncoding encoding = ansiEncoding ?? GetStrictWindowsAnsiEncoding();

            byte[]? encodedUser = null;
            byte[]? encodedPassword = null;
            try
            {
                try
                {
                    encodedUser = encoding.GetBytes(qualifiedUser);
                }
                catch (EncoderFallbackException ex)
                {
                    throw new VncAuthenticationException(
                        "VNC Windows authentication username/domain contains characters that cannot be represented in the Windows ANSI code page.",
                        ex);
                }

                try
                {
                    encodedPassword = encoding.GetBytes(password);
                }
                catch (EncoderFallbackException ex)
                {
                    throw new VncAuthenticationException(
                        "VNC Windows authentication password contains characters that cannot be represented in the Windows ANSI code page.",
                        ex);
                }

                if (encodedUser.Length == 0 || encodedUser.Length > MaxEncodedUserBytes)
                {
                    throw new VncAuthenticationException(
                        $"VNC Windows authentication username/domain exceeds the UltraVNC MS-Logon limit of {MaxEncodedUserBytes} bytes.");
                }

                if (encodedPassword.Length == 0 || encodedPassword.Length > MaxEncodedPasswordBytes)
                {
                    throw new VncAuthenticationException(
                        $"VNC Windows authentication password exceeds the UltraVNC MS-Logon limit of {MaxEncodedPasswordBytes} bytes.");
                }

                userBuffer256 = new byte[UserBufferBytes];
                passwordBuffer64 = new byte[PasswordBufferBytes];
                Buffer.BlockCopy(encodedUser, 0, userBuffer256, 0, encodedUser.Length);
                Buffer.BlockCopy(encodedPassword, 0, passwordBuffer64, 0, encodedPassword.Length);
            }
            finally
            {
                if (encodedUser != null)
                    CryptographicOperations.ZeroMemory(encodedUser);
                if (encodedPassword != null)
                    CryptographicOperations.ZeroMemory(encodedPassword);
            }
        }

        internal static string FormatDomainQualifiedUsername(string trimmedDomain, string username)
        {
            int slashIndex = username.IndexOf('\\', StringComparison.Ordinal);
            if (slashIndex >= 0)
            {
                string userPrefix = username[..slashIndex];
                if (slashIndex == 0 || slashIndex == username.Length - 1)
                    throw new VncAuthenticationException("VNC Windows authentication username has an invalid DOMAIN\\user format.");

                if (!string.IsNullOrEmpty(trimmedDomain) &&
                    !string.Equals(userPrefix, trimmedDomain, StringComparison.OrdinalIgnoreCase))
                {
                    throw new VncAuthenticationException(
                        "Conflicting Domain property and domain-qualified Username (DOMAIN\\user) in VNC Windows authentication.");
                }

                return username;
            }

            if (username.Contains('@', StringComparison.Ordinal))
            {
                if (!string.IsNullOrEmpty(trimmedDomain))
                {
                    throw new VncAuthenticationException(
                        "Conflicting Domain property and UPN Username (user@domain) in VNC Windows authentication. Leave Domain empty when using UPN format.");
                }

                return username;
            }

            return string.IsNullOrEmpty(trimmedDomain)
                ? username
                : string.Concat(trimmedDomain, "\\", username);
        }

        internal static void DeriveMsLogonIVKeyMaterial(
            ReadOnlySpan<byte> sharedSecret32,
            Span<byte> encryptionKey32,
            Span<byte> userNonce24,
            Span<byte> passwordNonce24)
        {
            if (sharedSecret32.Length != X25519KeyBytes)
                throw new ArgumentException("Shared secret must be 32 bytes.", nameof(sharedSecret32));
            if (encryptionKey32.Length != XChaChaKeyBytes)
                throw new ArgumentException("Encryption key buffer must be 32 bytes.", nameof(encryptionKey32));
            if (userNonce24.Length != XChaChaNonceBytes || passwordNonce24.Length != XChaChaNonceBytes)
                throw new ArgumentException("Nonce buffers must be 24 bytes.");

            ComputeKeyedBlake2b(sharedSecret32, MsLogon4KeyLabel, encryptionKey32);
            ComputeKeyedBlake2b(sharedSecret32, MsLogon4FirstFieldNonceLabel, userNonce24);
            ComputeKeyedBlake2b(sharedSecret32, MsLogon4SecondFieldNonceLabel, passwordNonce24);
        }

        internal static byte[] BuildMsLogonIVClientPayload(
            ReadOnlySpan<byte> serverPublicKey32,
            ReadOnlySpan<byte> clientPrivateKey32,
            ReadOnlySpan<byte> userPlain256,
            ReadOnlySpan<byte> passwordPlain64)
        {
            ValidateMsLogonInputs(serverPublicKey32, clientPrivateKey32, userPlain256, passwordPlain64);

            byte[] clientPublicKey = new byte[X25519KeyBytes];
            byte[] sharedSecret = new byte[X25519KeyBytes];
            byte[] encKey = new byte[XChaChaKeyBytes];
            byte[] userNonce = new byte[XChaChaNonceBytes];
            byte[] passNonce = new byte[XChaChaNonceBytes];
            try
            {
                ComputeValidatedX25519(clientPrivateKey32, serverPublicKey32, clientPublicKey, sharedSecret);
                DeriveMsLogonIVKeyMaterial(sharedSecret, encKey, userNonce, passNonce);
                CryptographicOperations.ZeroMemory(sharedSecret);

                byte[] payload = new byte[MsLogonIVClientPayloadBytes];
                Buffer.BlockCopy(clientPublicKey, 0, payload, 0, X25519KeyBytes);

                EncryptXChaCha20Poly1305(
                    encKey,
                    userNonce,
                    userPlain256,
                    payload.AsSpan(X25519KeyBytes, UserBufferBytes + Poly1305TagBytes));

                EncryptXChaCha20Poly1305(
                    encKey,
                    passNonce,
                    passwordPlain64,
                    payload.AsSpan(X25519KeyBytes + UserBufferBytes + Poly1305TagBytes, PasswordBufferBytes + Poly1305TagBytes));

                return payload;
            }
            finally
            {
                CryptographicOperations.ZeroMemory(sharedSecret);
                CryptographicOperations.ZeroMemory(encKey);
                CryptographicOperations.ZeroMemory(userNonce);
                CryptographicOperations.ZeroMemory(passNonce);
            }
        }

        internal static byte[] BuildMsLogonIIIClientPayload(
            ReadOnlySpan<byte> serverPublicKey32,
            ReadOnlySpan<byte> clientPrivateKey32,
            ReadOnlySpan<byte> userPlain256,
            ReadOnlySpan<byte> passwordPlain64)
        {
            ValidateMsLogonInputs(serverPublicKey32, clientPrivateKey32, userPlain256, passwordPlain64);

            byte[] clientPublicKey = new byte[X25519KeyBytes];
            byte[] sharedSecret = new byte[X25519KeyBytes];
            byte[] shaDigest = new byte[32];
            byte[]? encUser = null;
            byte[]? encPass = null;
            try
            {
                ComputeValidatedX25519(clientPrivateKey32, serverPublicKey32, clientPublicKey, sharedSecret);
                SHA256.HashData(sharedSecret, shaDigest);
                CryptographicOperations.ZeroMemory(sharedSecret);

                ReadOnlySpan<byte> rawKey8 = shaDigest.AsSpan(0, 8);
                encUser = VncDesHelper.EncryptMsLogonCbc(rawKey8, userPlain256);
                encPass = VncDesHelper.EncryptMsLogonCbc(rawKey8, passwordPlain64);

                byte[] payload = new byte[MsLogonIIIClientPayloadBytes];
                Buffer.BlockCopy(clientPublicKey, 0, payload, 0, X25519KeyBytes);
                Buffer.BlockCopy(encUser, 0, payload, X25519KeyBytes, UserBufferBytes);
                Buffer.BlockCopy(encPass, 0, payload, X25519KeyBytes + UserBufferBytes, PasswordBufferBytes);
                return payload;
            }
            finally
            {
                CryptographicOperations.ZeroMemory(sharedSecret);
                CryptographicOperations.ZeroMemory(shaDigest);
                if (encUser != null)
                    CryptographicOperations.ZeroMemory(encUser);
                if (encPass != null)
                    CryptographicOperations.ZeroMemory(encPass);
            }
        }

        /// <summary>
        /// Executes the complete RFB banner + security-type negotiation + authentication
        /// exchange on <paramref name="stream"/>, returning the negotiated minor version
        /// and authentication scheme so the caller can proceed directly to <c>ClientInit</c>.
        /// </summary>
        internal static VncHandshakeOutcome PerformHandshake(
            Stream stream,
            ProtocolVNC.AuthMode authMode,
            string? domain,
            string? username,
            Func<string?> getPassword,
            bool noCredentialsForced,
            TextEncoding? ansiEncoding = null,
            Action? writeRepeaterProxyAddress = null)
        {
            ArgumentNullException.ThrowIfNull(getPassword);

            return PerformHandshake(
                stream,
                authMode,
                getWindowsCredentials: () =>
                {
                    if (noCredentialsForced)
                    {
                        throw new VncAuthenticationException(
                            "VNC Windows authentication (MS-Logon) requires a username and password and cannot proceed when 'Connect without credentials' is requested.");
                    }

                    return (domain, username, getPassword());
                },
                getVncPassword: getPassword,
                ansiEncoding: ansiEncoding,
                writeRepeaterProxyAddress: writeRepeaterProxyAddress);
        }

        /// <summary>
        /// Executes the complete RFB banner + security-type negotiation + authentication
        /// exchange on <paramref name="stream"/>, acquiring credentials lazily only after
        /// verifying the server offers an admissible security type for <paramref name="authMode"/>.
        /// </summary>
        internal static VncHandshakeOutcome PerformHandshake(
            Stream stream,
            ProtocolVNC.AuthMode authMode,
            Func<(string? Domain, string? Username, string? Password)> getWindowsCredentials,
            Func<string?> getVncPassword,
            TextEncoding? ansiEncoding = null,
            Action? writeRepeaterProxyAddress = null)
        {
            ArgumentNullException.ThrowIfNull(stream);
            ArgumentNullException.ThrowIfNull(getWindowsCredentials);
            ArgumentNullException.ThrowIfNull(getVncPassword);

            byte[]? userPlain256 = null;
            byte[]? passPlain64 = null;
            try
            {
                int negotiatedMinor = NegotiateProtocolVersion(stream, writeRepeaterProxyAddress);
                if (negotiatedMinor < 7)
                {
                    VncNegotiatedAuthKind legacyKind = PerformPre37Authentication(
                        stream,
                        authMode,
                        getWindowsCredentials,
                        getVncPassword,
                        ansiEncoding,
                        ref userPlain256,
                        ref passPlain64);
                    return new VncHandshakeOutcome(negotiatedMinor, legacyKind);
                }

                var seenTypes = new HashSet<byte>();
                for (int round = 0; round < 2; round++)
                {
                    int typeCount = ReadSingleByte(stream);
                    if (typeCount == 0)
                    {
                        string reason = ReadBoundedFailureReason(stream);
                        throw new VncAuthenticationException(
                            $"The VNC server rejected the connection before authentication: {reason}",
                            isTerminalAuthFailure: false);
                    }

                    byte[] offeredTypes = new byte[typeCount];
                    ReadExact(stream, offeredTypes);

                    if (authMode == ProtocolVNC.AuthMode.AuthWin)
                    {
                        byte selected = SelectWindowsSecurityType(offeredTypes, seenTypes, round);
                        seenTypes.Add(selected);

                        if (selected == SecurityTypeUltraVnc)
                        {
                            WriteSingleByte(stream, selected);
                            uint contResult = ReadUInt32BigEndian(stream);
                            if (contResult != AuthResultContinue)
                            {
                                string reason = TryReadFailureReason(stream, negotiatedMinor, contResult);
                                throw new VncAuthenticationException(
                                    $"Unexpected response 0x{contResult:X8} after UltraVNC capability negotiation: {reason}");
                            }
                            continue;
                        }

                        // Acquire and validate Windows credentials before committing the MS-Logon selection byte on the wire.
                        (string? winDomain, string? winUser, string? winPass) = getWindowsCredentials();
                        BuildCredentialBuffers(winDomain, winUser, winPass, ansiEncoding, out userPlain256, out passPlain64);

                        WriteSingleByte(stream, selected);
                        ExecuteMsLogonExchange(stream, selected, userPlain256, passPlain64);
                        VerifyTerminalAuthResult(stream, negotiatedMinor);
                        return new VncHandshakeOutcome(
                            negotiatedMinor,
                            selected == SecurityTypeMsLogonIV
                                ? VncNegotiatedAuthKind.UltraVncMsLogonIV
                                : VncNegotiatedAuthKind.UltraVncMsLogonIII);
                    }
                    else
                    {
                        byte selected = SelectClassicVncSecurityType(offeredTypes);
                        WriteSingleByte(stream, selected);

                        if (selected == SecurityTypeNone)
                        {
                            if (negotiatedMinor >= 8)
                                VerifyTerminalAuthResult(stream, negotiatedMinor);
                            return new VncHandshakeOutcome(negotiatedMinor, VncNegotiatedAuthKind.None);
                        }

                        ExecuteClassicVncChallenge(stream, getVncPassword);
                        VerifyTerminalAuthResult(stream, negotiatedMinor);
                        return new VncHandshakeOutcome(negotiatedMinor, VncNegotiatedAuthKind.ClassicVncDes);
                    }
                }

                throw new VncAuthenticationException(
                    "VNC authentication exceeded the maximum allowed security continuation rounds.");
            }
            finally
            {
                if (userPlain256 != null)
                    CryptographicOperations.ZeroMemory(userPlain256);
                if (passPlain64 != null)
                    CryptographicOperations.ZeroMemory(passPlain64);
            }
        }

        internal static int NegotiateProtocolVersion(Stream stream, Action? writeRepeaterProxyAddress = null)
        {
            Span<byte> banner = stackalloc byte[12];
            ReadExact(stream, banner);

            if ( banner.SequenceEqual("RFB 000.000\n"u8))
            {
                writeRepeaterProxyAddress?.Invoke();
                ReadExact(stream, banner);
            }

            if (banner[0] != (byte)'R' ||
                banner[1] != (byte)'F' ||
                banner[2] != (byte)'B' ||
                banner[3] != (byte)' ' ||
                banner[7] != (byte)'.' ||
                banner[11] != (byte)'\n' ||
                !TryParseThreeAsciiDigits(banner.Slice(4, 3), out int major) ||
                !TryParseThreeAsciiDigits(banner.Slice(8, 3), out int minor))
            {
                throw new NotSupportedException("Invalid RFB protocol version banner received from VNC server.");
            }

            int negotiatedMinor;
            if (major == 4 && minor == 1)
            {
                negotiatedMinor = 8; // RealVNC 4.001
            }
            else if (major == 3)
            {
                if (minor >= 8)
                {
                    // Covers standard 3.8, Apple 3.889, and UltraVNC 3.18
                    negotiatedMinor = 8;
                }
                else if (minor == 7)
                {
                    negotiatedMinor = 7;
                }
                else if (minor is 3 or 4 or 6 or 14 or 16)
                {
                    // Standard 3.3 and UltraVNC 3.4 / 3.6 / 3.14 / 3.16 minor conventions
                    negotiatedMinor = 3;
                }
                else
                {
                    throw new NotSupportedException(
                        string.Create(CultureInfo.InvariantCulture, $"Unsupported RFB protocol version {major}.{minor}."));
                }
            }
            else
            {
                throw new NotSupportedException(
                    string.Create(CultureInfo.InvariantCulture, $"Unsupported RFB protocol version {major}.{minor}."));
            }

            byte[] response = RepeaterAndBannerAscii.GetBytes(
                string.Create(CultureInfo.InvariantCulture, $"RFB 003.00{negotiatedMinor}\n"));
            stream.Write(response, 0, response.Length);
            stream.Flush();
            return negotiatedMinor;
        }

        internal static string ReadBoundedFailureReason(Stream stream)
        {
            uint reasonLen = ReadUInt32BigEndian(stream);
            if (reasonLen > MaxFailureReasonBytes)
            {
                throw new VncAuthenticationException(
                    $"VNC server sent an invalid failure-reason length ({reasonLen} bytes; maximum allowed is {MaxFailureReasonBytes}).");
            }

            if (reasonLen == 0)
                return "Authentication rejected by server.";

            byte[] raw = new byte[(int)reasonLen];
            ReadExact(stream, raw);
            return SanitizeServerText(TextEncoding.UTF8.GetString(raw));
        }

        private static VncNegotiatedAuthKind PerformPre37Authentication(
            Stream stream,
            ProtocolVNC.AuthMode authMode,
            Func<(string? Domain, string? Username, string? Password)> getWindowsCredentials,
            Func<string?> getVncPassword,
            TextEncoding? ansiEncoding,
            ref byte[]? userPlain256,
            ref byte[]? passPlain64)
        {
            uint scheme = ReadUInt32BigEndian(stream);
            if (scheme == SecurityTypeInvalid)
            {
                string reason = ReadBoundedFailureReason(stream);
                throw new VncAuthenticationException(
                    $"The VNC server rejected the connection before authentication: {reason}",
                    isTerminalAuthFailure: false);
            }

            if (scheme is SecurityTypeMsLogonI or SecurityTypeMsLogonII or LegacySecurityTypeMsLogonII)
                throw new VncAuthenticationException(LegacyMsLogonRefusalMessage);

            if (authMode == ProtocolVNC.AuthMode.AuthWin)
            {
                if (scheme is SecurityTypeMsLogonIV or SecurityTypeMsLogonIII)
                {
                    (string? winDomain, string? winUser, string? winPass) = getWindowsCredentials();
                    BuildCredentialBuffers(winDomain, winUser, winPass, ansiEncoding, out userPlain256, out passPlain64);

                    ExecuteMsLogonExchange(stream, (byte)scheme, userPlain256, passPlain64);
                    VerifyTerminalAuthResult(stream, negotiatedMinor: 3);
                    return scheme == SecurityTypeMsLogonIV
                        ? VncNegotiatedAuthKind.UltraVncMsLogonIV
                        : VncNegotiatedAuthKind.UltraVncMsLogonIII;
                }

                if (scheme is SecurityTypeNone or SecurityTypeVncAuth)
                {
                    throw new VncAuthenticationException(
                        "Connection is configured for Windows authentication (UltraVNC MS-Logon), " +
                        "but the VNC server offered standard VNC authentication. Refusing to send Windows credentials.");
                }

                throw new VncAuthenticationException(
                    $"The VNC server requested unsupported pre-3.7 security scheme 0x{scheme:X8} while Windows authentication was required.");
            }

            if (scheme == SecurityTypeNone)
                return VncNegotiatedAuthKind.None;

            if (scheme == SecurityTypeVncAuth)
            {
                ExecuteClassicVncChallenge(stream, getVncPassword);
                VerifyTerminalAuthResult(stream, negotiatedMinor: 3);
                return VncNegotiatedAuthKind.ClassicVncDes;
            }

            if (scheme is SecurityTypeMsLogonIII or SecurityTypeMsLogonIV)
            {
                throw new VncAuthenticationException(
                    "The VNC server requires Windows authentication (UltraVNC MS-Logon). " +
                    "Set 'Authentication mode' to 'Windows' in the connection properties.");
            }

            throw new VncAuthenticationException(
                $"The VNC server requested an unsupported security scheme (0x{scheme:X8}).");
        }

        private static byte SelectWindowsSecurityType(ReadOnlySpan<byte> offeredTypes, HashSet<byte> seenTypes, int round)
        {
            // Always prefer AEAD MS-Logon IV (0x77) over DES-CBC MS-Logon III (0x76), regardless of server list order.
            if (ContainsByte(offeredTypes, SecurityTypeMsLogonIV))
                return SecurityTypeMsLogonIV;

            if (ContainsByte(offeredTypes, SecurityTypeMsLogonIII))
                return SecurityTypeMsLogonIII;

            if (round == 0 &&
                !seenTypes.Contains(SecurityTypeUltraVnc) &&
                ContainsByte(offeredTypes, SecurityTypeUltraVnc) &&
                !ContainsOnlyUnsupportedMandatoryLayers(offeredTypes))
            {
                return SecurityTypeUltraVnc;
            }

            if (ContainsByte(offeredTypes, SecurityTypeMsLogonII) || ContainsByte(offeredTypes, SecurityTypeMsLogonI))
                throw new VncAuthenticationException(LegacyMsLogonRefusalMessage);

            if (ContainsByte(offeredTypes, SecurityTypeVncAuth) || ContainsByte(offeredTypes, SecurityTypeNone))
            {
                throw new VncAuthenticationException(
                    "Connection is configured for Windows authentication (UltraVNC MS-Logon), " +
                    "but the VNC server only offered standard VNC authentication. Refusing to send Windows credentials.");
            }

            if (ContainsByte(offeredTypes, SecurityTypeSecureVncPluginNew) ||
                ContainsByte(offeredTypes, SecurityTypeSecureVncPluginOld))
            {
                throw new VncAuthenticationException(
                    "The VNC server requires an UltraVNC DSM encryption plugin, which is not supported by mRemoteNG.");
            }

            if (ContainsByte(offeredTypes, SecurityTypeUltraVncScPrompt) ||
                ContainsByte(offeredTypes, SecurityTypeUltraVncSessionSelect))
            {
                throw new VncAuthenticationException(
                    "The VNC server requires UltraVNC SC_PROMPT or SessionSelect pre-authentication, which is not supported.");
            }

            throw new VncAuthenticationException(
                $"The VNC server did not offer UltraVNC MS-Logon IV (0x77) or MS-Logon III (0x76) (offered: {FormatTypeList(offeredTypes)}).");
        }

        private static byte SelectClassicVncSecurityType(ReadOnlySpan<byte> offeredTypes)
        {
            for (int i = 0; i < offeredTypes.Length; i++)
            {
                byte t = offeredTypes[i];
                if (t is SecurityTypeNone or SecurityTypeVncAuth)
                    return t;
            }

            if (ContainsByte(offeredTypes, SecurityTypeMsLogonIV) || ContainsByte(offeredTypes, SecurityTypeMsLogonIII))
            {
                throw new VncAuthenticationException(
                    "The VNC server requires Windows authentication (UltraVNC MS-Logon). " +
                    "Set 'Authentication mode' to 'Windows' in the connection properties.");
            }

            if (ContainsByte(offeredTypes, SecurityTypeMsLogonII) || ContainsByte(offeredTypes, SecurityTypeMsLogonI))
                throw new VncAuthenticationException(LegacyMsLogonRefusalMessage);

            throw new VncAuthenticationException(
                $"The VNC server uses an unsupported authentication scheme (offered: {FormatTypeList(offeredTypes)}).");
        }

        private static bool ContainsOnlyUnsupportedMandatoryLayers(ReadOnlySpan<byte> offeredTypes)
        {
            bool sawUnsupportedLayer = false;
            for (int i = 0; i < offeredTypes.Length; i++)
            {
                byte t = offeredTypes[i];
                if (t is SecurityTypeUltraVnc or SecurityTypeClientInitExtraMsgNew or SecurityTypeClientInitExtraMsgOld)
                    continue;
                if (t is SecurityTypeSecureVncPluginNew or SecurityTypeSecureVncPluginOld or SecurityTypeUltraVncScPrompt or SecurityTypeUltraVncSessionSelect)
                {
                    sawUnsupportedLayer = true;
                    continue;
                }
                return false;
            }
            return sawUnsupportedLayer;
        }

        private static void ExecuteMsLogonExchange(Stream stream, byte selectedSecurityType, byte[] userPlain256, byte[] passPlain64)
        {
            byte[] serverPublicKey = new byte[X25519KeyBytes];
            ReadExact(stream, serverPublicKey);

            byte[] clientPrivateKey = new byte[X25519KeyBytes];
            byte[]? payload = null;
            try
            {
                var secureRandom = new SecureRandom();
                X25519.GeneratePrivateKey(secureRandom, clientPrivateKey);

                payload = selectedSecurityType == SecurityTypeMsLogonIV
                    ? BuildMsLogonIVClientPayload(serverPublicKey, clientPrivateKey, userPlain256, passPlain64)
                    : BuildMsLogonIIIClientPayload(serverPublicKey, clientPrivateKey, userPlain256, passPlain64);

                CryptographicOperations.ZeroMemory(clientPrivateKey);
                stream.Write(payload, 0, payload.Length);
                stream.Flush();
            }
            finally
            {
                CryptographicOperations.ZeroMemory(clientPrivateKey);
                if (payload != null)
                    CryptographicOperations.ZeroMemory(payload);
            }
        }

        private static void ExecuteClassicVncChallenge(Stream stream, Func<string?> getPassword)
        {
            string? password = getPassword();
            if (password == null)
                throw new VncAuthenticationException("VNC authentication was cancelled (no password supplied).");

            byte[] challenge = new byte[16];
            ReadExact(stream, challenge);
            byte[] response = VncDesHelper.EncryptChallenge(password, challenge);
            try
            {
                stream.Write(response, 0, response.Length);
                stream.Flush();
            }
            finally
            {
                CryptographicOperations.ZeroMemory(response);
            }
        }

        private static void VerifyTerminalAuthResult(Stream stream, int negotiatedMinor)
        {
            uint result = ReadUInt32BigEndian(stream);
            if (result == AuthResultOk)
                return;

            if (result == AuthResultContinue)
            {
                throw new VncAuthenticationException(
                    "VNC server requested an unexpected multi-stage authentication continuation after credentials were submitted.");
            }

            string reason = TryReadFailureReason(stream, negotiatedMinor, result);
            string prefix = result == AuthResultTooMany
                ? "VNC authentication throttled (too many attempts)"
                : "VNC authentication failed";
            throw new VncAuthenticationException($"{prefix}: {reason}", isTerminalAuthFailure: true);
        }

        private static string TryReadFailureReason(Stream stream, int negotiatedMinor, uint authResult)
        {
            if (negotiatedMinor >= 8 || authResult == AuthResultFailedExtended)
                return ReadBoundedFailureReason(stream);
            return "Authentication rejected by server.";
        }

        private static void ValidateMsLogonInputs(
            ReadOnlySpan<byte> serverPublicKey32,
            ReadOnlySpan<byte> clientPrivateKey32,
            ReadOnlySpan<byte> userPlain256,
            ReadOnlySpan<byte> passwordPlain64)
        {
            if (serverPublicKey32.Length != X25519KeyBytes)
                throw new ArgumentException("Server X25519 public key must be 32 bytes.", nameof(serverPublicKey32));
            if (clientPrivateKey32.Length != X25519KeyBytes)
                throw new ArgumentException("Client X25519 private key must be 32 bytes.", nameof(clientPrivateKey32));
            if (userPlain256.Length != UserBufferBytes)
                throw new ArgumentException("User buffer must be 256 bytes.", nameof(userPlain256));
            if (passwordPlain64.Length != PasswordBufferBytes)
                throw new ArgumentException("Password buffer must be 64 bytes.", nameof(passwordPlain64));
        }

        private static void ComputeValidatedX25519(
            ReadOnlySpan<byte> clientPrivateKey32,
            ReadOnlySpan<byte> serverPublicKey32,
            byte[] clientPublicKey32,
            byte[] sharedSecret32)
        {
            byte[] skCopy = clientPrivateKey32.ToArray();
            byte[] serverPkCopy = serverPublicKey32.ToArray();
            try
            {
                X25519.GeneratePublicKey(skCopy, 0, clientPublicKey32, 0);
                bool valid = X25519.CalculateAgreement(skCopy, 0, serverPkCopy, 0, sharedSecret32, 0);
                if (!valid || IsAllZero(sharedSecret32))
                {
                    CryptographicOperations.ZeroMemory(sharedSecret32);
                    throw new VncAuthenticationException(
                        "UltraVNC MS-Logon X25519 key exchange failed: server sent an invalid or low-order public key.");
                }
            }
            finally
            {
                CryptographicOperations.ZeroMemory(skCopy);
            }
        }

        private static bool IsAllZero(ReadOnlySpan<byte> data)
        {
            byte acc = 0;
            for (int i = 0; i < data.Length; i++)
                acc |= data[i];
            return acc == 0;
        }

        private static void ComputeKeyedBlake2b(ReadOnlySpan<byte> key, ReadOnlySpan<byte> message, Span<byte> output)
        {
            byte[] keyBytes = key.ToArray();
            byte[] messageBytes = message.ToArray();
            byte[] outBytes = new byte[output.Length];
            Blake2bDigest? digest = null;
            try
            {
                digest = new Blake2bDigest(keyBytes, output.Length, null, null);
                digest.BlockUpdate(messageBytes, 0, messageBytes.Length);
                int written = digest.DoFinal(outBytes, 0);
                if (written != output.Length)
                    throw new InvalidOperationException("BLAKE2b digest produced an unexpected output length.");
                outBytes.CopyTo(output);
            }
            finally
            {
                digest?.ClearKey();
                CryptographicOperations.ZeroMemory(keyBytes);
                CryptographicOperations.ZeroMemory(outBytes);
            }
        }

        private static void EncryptXChaCha20Poly1305(
            byte[] key32,
            byte[] nonce24,
            ReadOnlySpan<byte> plaintext,
            Span<byte> destinationWithTag)
        {
            int expectedOutLen = plaintext.Length + Poly1305TagBytes;
            if (destinationWithTag.Length != expectedOutLen)
                throw new ArgumentException("Invalid XChaCha20-Poly1305 output buffer length.", nameof(destinationWithTag));

            byte[] plainCopy = plaintext.ToArray();
            byte[] cipherOut = new byte[expectedOutLen];
            try
            {
                var cipher = new XChaCha20Poly1305();
                var parameters = new AeadParameters(new KeyParameter(key32), Poly1305TagBytes * 8, nonce24, associatedText: null);
                cipher.Init(forEncryption: true, parameters);

                int len = cipher.ProcessBytes(plainCopy, 0, plainCopy.Length, cipherOut, 0);
                len += cipher.DoFinal(cipherOut, len);
                if (len != expectedOutLen)
                    throw new InvalidOperationException("XChaCha20-Poly1305 produced an unexpected ciphertext length.");

                cipherOut.CopyTo(destinationWithTag);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(plainCopy);
                CryptographicOperations.ZeroMemory(cipherOut);
            }
        }

        internal static byte[] DecryptXChaCha20Poly1305ForTest(
            byte[] key32,
            byte[] nonce24,
            ReadOnlySpan<byte> ciphertextWithTag)
        {
            byte[] inputCopy = ciphertextWithTag.ToArray();
            var cipher = new XChaCha20Poly1305();
            var parameters = new AeadParameters(new KeyParameter(key32), Poly1305TagBytes * 8, nonce24, associatedText: null);
            cipher.Init(forEncryption: false, parameters);

            byte[] plainOut = new byte[cipher.GetOutputSize(inputCopy.Length)];
            int len = cipher.ProcessBytes(inputCopy, 0, inputCopy.Length, plainOut, 0);
            len += cipher.DoFinal(plainOut, len);
            if (len != plainOut.Length)
                Array.Resize(ref plainOut, len);
            return plainOut;
        }

        private static bool TryParseThreeAsciiDigits(ReadOnlySpan<byte> digits, out int value)
        {
            value = 0;
            if (digits.Length != 3)
                return false;

            for (int i = 0; i < 3; i++)
            {
                int d = digits[i] - (byte)'0';
                if ((uint)d > 9u)
                    return false;
                value = (value * 10) + d;
            }
            return true;
        }

        private static bool ContainsByte(ReadOnlySpan<byte> span, byte target)
        {
            return span.IndexOf(target) >= 0;
        }

        private static string FormatTypeList(ReadOnlySpan<byte> types)
        {
            var sb = new StringBuilder(types.Length * 5);
            for (int i = 0; i < types.Length; i++)
            {
                if (i > 0)
                    sb.Append(", ");
                sb.Append("0x").Append(types[i].ToString("X2", CultureInfo.InvariantCulture));
            }
            return sb.ToString();
        }

        private static string SanitizeServerText(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
                return "Authentication rejected by server.";

            var sb = new StringBuilder(raw.Length);
            foreach (char ch in raw)
            {
                if (!char.IsControl(ch) || ch is ' ' or '\t')
                    sb.Append(ch);
                else if (ch is '\r' or '\n')
                    sb.Append(' ');
            }

            string cleaned = sb.ToString().Trim();
            return string.IsNullOrEmpty(cleaned) ? "Authentication rejected by server." : cleaned;
        }

        private static byte ReadSingleByte(Stream stream)
        {
            Span<byte> one = stackalloc byte[1];
            ReadExact(stream, one);
            return one[0];
        }

        private static void WriteSingleByte(Stream stream, byte value)
        {
            Span<byte> one = [value];
            stream.Write(one);
            stream.Flush();
        }

        private static uint ReadUInt32BigEndian(Stream stream)
        {
            Span<byte> buf = stackalloc byte[4];
            ReadExact(stream, buf);
            return BinaryPrimitives.ReadUInt32BigEndian(buf);
        }

        private static void ReadExact(Stream stream, Span<byte> buffer)
        {
            int total = 0;
            while (total < buffer.Length)
            {
                int read = stream.Read(buffer[total..]);
                if (read <= 0)
                    throw new EndOfStreamException("VNC server closed the connection unexpectedly during the RFB security handshake.");
                total += read;
            }
        }
    }
}
