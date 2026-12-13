using System;
using Oxp3AutoBypass;

// Pure C# 5 tests. The product test runner calls Run and adds its failure count.
internal static class ProfileTests
{
    private const string Fingerprint = "BOARD-AND-BIOS-FINGERPRINT";
    private const string SavedAtUtc = "2026-12-03T12:00:00.0000000Z";
    private static int passed;
    private static int failed;

    public static int Run()
    {
        passed = 0;
        failed = 0;
        Test("four exact boards select the intended transport and address pair", FourProfiles);
        Test("trim and ordinal case matching preserve the four approved products", TrimAndCase);
        Test("only the two existing manufacturer spellings are accepted", Manufacturers);
        Test("ambiguous or missing baseboards cannot select a profile", BoardCount);
        Test("only explicit OXP3 legacy spellings migrate", Oxp3Aliases);
        Test("X2 Mini Pro cannot fall through to the Intel Mini profile", MiniProIsDistinct);
        Test("APEX i, Air, X2, EVA and unknown suffixes remain excluded", UnrecognizedModels);
        Test("null and blank identities never select a profile", EmptyIdentities);
        Test("new profiles are marked experimental independently of transport", EvidenceFlags);
        Test("matching fingerprints and current bindings accept completed calibration", CurrentBindings);
        Test("a different board or BIOS fingerprint invalidates calibration", ChangedFingerprint);
        Test("missing completion timestamp cannot reuse calibration", MissingTimestamp);
        Test("binding mismatch and cross-model calibration are rejected", BindingMismatch);
        Test("binding comparison is exact and whitespace is not legacy", ExactBinding);
        Test("empty legacy binding is allowed only for original OXP3", LegacyOxp3Only);
        Test("a future profile binding invalidates both old and legacy calibration", ProfileUpdate);
        Test("legacy OXP3 calibration cannot cross to a different EC contract", LegacyContractChanged);
        Test("unknown profile or incomplete fingerprints cannot reuse calibration", MissingCalibrationInputs);
        Console.WriteLine("Profile tests: " + passed + " passed, " + failed + " failed.");
        return failed;
    }

    private static void Test(string name, Action test)
    {
        try
        {
            test();
            passed++;
            Console.WriteLine("PROFILE PASS " + name);
        }
        catch (Exception ex)
        {
            failed++;
            Console.WriteLine("PROFILE FAIL " + name + ": " + ex.Message);
        }
    }

    private static void Check(bool value, string message)
    {
        if (!value) throw new InvalidOperationException(message);
    }

    private static DeviceProfile Resolve(string product)
    {
        DeviceProfile p = DeviceProfiles.Resolve("ONE-NETBOOK", product, 1);
        Check(p != null, "Expected a recognized profile for " + product);
        return p;
    }

    private static DeviceProfile[] Four()
    {
        return new DeviceProfile[] { Resolve("ONEXPLAYER 3"), Resolve("ONEXPLAYER APEX"),
            Resolve("ONEXPLAYER X2Mini"), Resolve("ONEXPLAYER X2Mini PRO") };
    }

    private static bool Matches(DeviceProfile p, string binding)
    {
        return CalibrationRules.Matches(p, Fingerprint, Fingerprint, SavedAtUtc, binding);
    }

    private static void FourProfiles()
    {
        DeviceProfile[] p = Four();
        string[] ids = { "oxp3", "apex", "x2mini", "x2minipro" };
        DeviceTransport[] transports = { DeviceTransport.VendorWmi, DeviceTransport.OemType1,
            DeviceTransport.VendorWmi, DeviceTransport.OemType1 };
        ushort[] limits = { 0x04A3, 0x04E5, 0x04A3, 0x04E5 };
        ushort[] bypass = { 0x04A4, 0x04E6, 0x04A4, 0x04E6 };
        for (int i = 0; i < p.Length; i++)
        {
            Check(p[i].Id == ids[i], "Unexpected profile identity.");
            Check(p[i].Transport == transports[i], "Wrong EC transport.");
            Check(p[i].ChargeLimitRegister == limits[i], "Wrong charge-limit address.");
            Check(p[i].BypassRegister == bypass[i], "Wrong bypass address.");
        }
    }

    private static void TrimAndCase()
    {
        foreach (DeviceProfile p in Four())
        {
            DeviceProfile actual = DeviceProfiles.Resolve("  one-netbook  ",
                "\t" + p.BoardProduct.ToLowerInvariant() + "\r\n", 1);
            Check(Object.ReferenceEquals(p, actual), "Trim/case changed the selected profile.");
        }
    }

    private static void Manufacturers()
    {
        foreach (DeviceProfile p in Four())
        {
            Check(DeviceProfiles.Resolve(" one-netbook technology co., ltd. ", p.BoardProduct, 1) == p,
                "Existing long manufacturer spelling was rejected.");
            foreach (string maker in new string[] { "ACME ONE-NETBOOK", "ONE-NETBOOK LTD.",
                "ONE-NETBOOK TECHNOLOGYCO.,LTD.", "ONE-NETBOOK TECHNOLOGY CO., LTD", "AOKZOE" })
                Check(DeviceProfiles.Resolve(maker, p.BoardProduct, 1) == null,
                    "An unapproved manufacturer was accepted: " + maker);
        }
    }

    private static void BoardCount()
    {
        foreach (int count in new int[] { -1, 0, 2, Int32.MaxValue })
            foreach (DeviceProfile p in Four())
                Check(DeviceProfiles.Resolve("ONE-NETBOOK", p.BoardProduct, count) == null,
                    "A profile was selected with a non-single baseboard count.");
    }

    private static void Oxp3Aliases()
    {
        DeviceProfile original = Resolve("ONEXPLAYER 3");
        Check(Resolve("ONEXPLAYER3") == original, "Packed legacy OXP3 name did not map to OXP3.");
        Check(Resolve("ONEXPLAYER-3") == original, "Hyphenated legacy OXP3 name did not map to OXP3.");
        foreach (string product in new string[] { "ONE-X-PLAYER3", "ONEXPLAYER  3", "ONEXPLAYER3 EVA", "ONEXPLAYER-3 Air" })
            Check(DeviceProfiles.Resolve("ONE-NETBOOK", product, 1) == null,
                "Over-broad OXP3 normalization accepted " + product);
    }

    private static void MiniProIsDistinct()
    {
        DeviceProfile mini = Resolve("ONEXPLAYER X2Mini");
        DeviceProfile pro = Resolve("ONEXPLAYER X2Mini PRO");
        Check(mini != pro && mini.Binding != pro.Binding, "Mini and Mini Pro were merged.");
        Check(mini.Transport == DeviceTransport.VendorWmi && mini.BypassRegister == 0x04A4,
            "Intel Mini lost its WMI/A4 mapping.");
        Check(pro.Transport == DeviceTransport.OemType1 && pro.BypassRegister == 0x04E6,
            "Mini Pro inherited the conflicting Linux Fly/A4 mapping.");
    }

    private static void UnrecognizedModels()
    {
        string[] excluded = { "ONEXPLAYER X2", "ONEXPLAYER X2 EVA", "ONEXPLAYER Apex i",
            "ONEXPLAYER Apex Air", "ONEXPLAYER APEX EVA", "ONEXPLAYER APEX 2",
            "ONEXPLAYER X2Mini EVA", "ONEXPLAYER X2Mini PRO EVA", "ONEXPLAYER 3 EVA",
            "ONEXPLAYER X2 Mini", "ONEXPLAYER X2MiniPro", "ONEXPLAYERAPEX", "ONEXPLAYER X1Pro" };
        foreach (string product in excluded)
            Check(DeviceProfiles.Resolve("ONE-NETBOOK", product, 1) == null,
                "An unapproved model or spelling was accepted: " + product);
    }

    private static void EmptyIdentities()
    {
        foreach (string value in new string[] { null, "", " \t\r\n" })
        {
            Check(DeviceProfiles.Resolve(value, "ONEXPLAYER 3", 1) == null, "Blank manufacturer accepted.");
            Check(DeviceProfiles.Resolve("ONE-NETBOOK", value, 1) == null, "Blank product accepted.");
        }
    }

    private static void EvidenceFlags()
    {
        foreach (DeviceProfile p in Four())
        {
            Check(p.Experimental == (p.Id != "oxp3"), "Unexpected experimental status.");
            Check(!String.IsNullOrWhiteSpace(p.EvidenceStatus), "Evidence status is missing.");
            Check(!String.IsNullOrWhiteSpace(p.DisplayName), "Display name is missing.");
        }
    }

    private static void CurrentBindings()
    {
        DeviceProfile[] profiles = Four();
        for (int i = 0; i < profiles.Length; i++)
        {
            Check(Matches(profiles[i], profiles[i].Binding), "Current complete calibration was rejected.");
            for (int j = 0; j < i; j++)
                Check(profiles[i].Binding != profiles[j].Binding, "Two models share a calibration binding.");
        }
    }

    private static void ChangedFingerprint()
    {
        foreach (DeviceProfile p in Four())
        {
            Check(!CalibrationRules.Matches(p, Fingerprint + "-NEW-BIOS", Fingerprint, SavedAtUtc, p.Binding),
                "A changed fingerprint retained calibration.");
            Check(!CalibrationRules.Matches(p, Fingerprint, Fingerprint.ToLowerInvariant(), SavedAtUtc, p.Binding),
                "Fingerprint comparison was not exact.");
        }
    }

    private static void MissingTimestamp()
    {
        foreach (DeviceProfile p in Four())
            foreach (string timestamp in new string[] { null, "", " \t" })
                Check(!CalibrationRules.Matches(p, Fingerprint, Fingerprint, timestamp, p.Binding),
                    "Calibration without a completion timestamp was accepted.");
    }

    private static void BindingMismatch()
    {
        DeviceProfile[] profiles = Four();
        for (int i = 0; i < profiles.Length; i++)
        {
            Check(!Matches(profiles[i], profiles[i].Binding + "-old"), "Stale binding was accepted.");
            for (int j = 0; j < profiles.Length; j++)
                if (i != j)
                    Check(!Matches(profiles[i], profiles[j].Binding), "Another model's calibration was accepted.");
        }
    }

    private static void ExactBinding()
    {
        foreach (DeviceProfile p in Four())
        {
            Check(!Matches(p, " " + p.Binding), "Binding was trimmed.");
            Check(!Matches(p, p.Binding.ToUpperInvariant()), "Binding was compared without case.");
            Check(!Matches(p, " \t"), "Whitespace binding was treated as legacy.");
        }
    }

    private static void LegacyOxp3Only()
    {
        foreach (DeviceProfile p in Four())
        {
            bool expected = p.Id == "oxp3";
            Check(Matches(p, null) == expected, "Null legacy binding crossed model boundaries.");
            Check(Matches(p, "") == expected, "Empty legacy binding crossed model boundaries.");
        }
    }

    private static DeviceProfile Changed(DeviceProfile original, string binding,
        DeviceTransport transport, ushort limit, ushort bypass)
    {
        return new DeviceProfile(original.Id, original.DisplayName, original.BoardProduct, binding,
            transport, limit, bypass, original.EvidenceStatus, original.Experimental);
    }

    private static void ProfileUpdate()
    {
        foreach (DeviceProfile old in Four())
        {
            DeviceProfile updated = Changed(old, old.Binding + "-revision2", old.Transport,
                old.ChargeLimitRegister, old.BypassRegister);
            Check(!Matches(updated, old.Binding), "A previous profile version retained calibration.");
            Check(!Matches(updated, null) && !Matches(updated, ""), "Legacy binding bypassed a profile update.");
            Check(Matches(updated, updated.Binding), "New calibration for updated profile was rejected.");
        }
    }

    private static void LegacyContractChanged()
    {
        DeviceProfile old = Resolve("ONEXPLAYER 3");
        DeviceProfile changedAddress = Changed(old, old.Binding, old.Transport, 0x04E5, 0x04E6);
        DeviceProfile changedTransport = Changed(old, old.Binding, DeviceTransport.OemType1,
            old.ChargeLimitRegister, old.BypassRegister);
        Check(!Matches(changedAddress, ""), "Legacy calibration accepted a different register pair.");
        Check(!Matches(changedTransport, ""), "Legacy calibration accepted a different transport.");
    }

    private static void MissingCalibrationInputs()
    {
        DeviceProfile p = Resolve("ONEXPLAYER 3");
        Check(!CalibrationRules.Matches(null, Fingerprint, Fingerprint, SavedAtUtc, p.Binding), "Null profile accepted.");
        foreach (string value in new string[] { null, "", " \t" })
        {
            Check(!CalibrationRules.Matches(p, value, value, SavedAtUtc, p.Binding), "Empty matching fingerprints accepted.");
            Check(!CalibrationRules.Matches(p, Fingerprint, value, SavedAtUtc, p.Binding), "Missing saved fingerprint accepted.");
        }
    }
}
