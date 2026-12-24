using System;
using System.IO;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using Xunit;

namespace Proptastic.Tests.Contract;

public class ContractPinTests
{
    [Fact]
    public void The_copy_is_the_file_the_pin_names()
    {
        var pin = JsonNode.Parse(File.ReadAllText(Contract.PathOf("contract/pin.json")))!;
        var copy = File.ReadAllBytes(Contract.PathOf("contract/v1.json"));
        var sum = Convert.ToHexStringLower(SHA256.HashData(copy));
        Assert.Equal((string?)pin["sha256"], sum);
        Assert.Equal("proptastic.contract/v1", (string?)Contract.Section("schema"));
    }
}
