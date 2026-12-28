using PrinterApp.Devices.Identity;
using static PrinterApp.Devices.Tests.Tools.Sample;

namespace PrinterApp.Devices.Tests;

public class DeviceIdentityTests
{
    [Fact]
    public void The_same_uuid_is_the_same_device() =>
        Assert.Equal(IdentityMatch.Same, Who(Uuid).Compare(Who(Uuid, model: "Renamed")));

    [Fact]
    public void Another_uuid_or_serial_number_is_another_device_whatever_the_rest_says()
    {
        Assert.Equal(IdentityMatch.Different, Who(Uuid, "ABC123", Mac).Compare(Who(OtherUuid, "ABC123", Mac)));
        Assert.Equal(IdentityMatch.Different, Who(Uuid, "ABC123").Compare(Who(Uuid, "ABC124")));
    }

    [Fact]
    public void A_serial_number_or_a_mac_address_needs_the_same_model()
    {
        Assert.Equal(IdentityMatch.Same, Who(serial: "abc123").Compare(Who(serial: "ABC123")));
        Assert.Equal(IdentityMatch.Same, Who(mac: Mac).Compare(Who(mac: Mac)));
        Assert.Equal(IdentityMatch.Unknown, Who(serial: "ABC123").Compare(Who(serial: "ABC123", model: "Other")));
        Assert.Equal(IdentityMatch.Unknown, Who(mac: Mac).Compare(Who(mac: Mac, model: null)));
    }

    [Fact]
    public void A_mac_address_proves_nothing_once_a_better_proof_is_known()
    {
        Assert.Equal(IdentityMatch.Unknown, Who(Uuid, mac: Mac).Compare(Who(mac: Mac)));
        Assert.Equal(IdentityMatch.Unknown, Who(mac: Mac).Compare(Who(serial: "ABC123", mac: Mac)));
    }

    [Fact]
    public void Nothing_in_common_proves_nothing()
    {
        Assert.Equal(IdentityMatch.Unknown, Who().Compare(Who()));
        Assert.Equal(IdentityMatch.Unknown, Who(Uuid).Compare(Who(serial: "ABC123")));
    }

    [Fact]
    public void Its_text_holds_no_private_data()
    {
        var text = Who(Uuid, "ABC123", Mac).ToString();
        Assert.DoesNotContain("1111", text);
        Assert.DoesNotContain("ABC123", text);
        Assert.DoesNotContain(Mac.ToString(), text);
    }
}
