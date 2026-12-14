
using CoreWCF;
using System.Runtime.Serialization;

namespace RentalService.Soap;

[ServiceContract(
    Name = "RentalAvailabilitySoap",
    Namespace = "urn:scm-4243:rental:soap"
)]
public interface IRentalAvailabilitySoap
{
    [OperationContract]
    Task<AvailabilitySoapResponse> GetAvailability(
        AvailabilitySoapRequest request
    );
}

[DataContract(Namespace = "urn:scm-4243:rental:soap")]
public class AvailabilitySoapRequest
{
    [DataMember(Order = 1, IsRequired = true)]
    public string ResourceId { get; set; } = string.Empty;
}

[DataContract(Namespace = "urn:scm-4243:rental:soap")]
public class AvailabilitySoapResponse
{
    [DataMember(Order = 1)]
    public string ResourceId { get; set; } = string.Empty;

    [DataMember(Order = 2)]
    public int AvailableCredits { get; set; }
}
