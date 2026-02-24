// GPhys - Gorilla Physics
// The experience Gorilla Tag was meant to be
//
// Copyright (C) 2024-2026  Rhosyn Celyn
// Lambda Reclamation / GPhys Team
// https://github.com/Gorilla-Physics
//
// This file is part of GPhys and is licensed under the GPhys License.
//
// You must provide full credit to "Rhosyn Celyn" and the "Lambda Reclamation / GPhys Team"
// wherever this code or assets are used, distributed, or modified.
//
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND.
// See the GPhys License for details.

namespace CustomWebSocketSharp;

public enum CloseStatusCode : ushort
{
	Normal = 1000,
	Away = 1001,
	ProtocolError = 1002,
	UnsupportedData = 1003,
	Undefined = 1004,
	NoStatus = 1005,
	Abnormal = 1006,
	InvalidData = 1007,
	PolicyViolation = 1008,
	TooBig = 1009,
	MandatoryExtension = 1010,
	ServerError = 1011,
	TlsHandshakeFailure = 1015
}
