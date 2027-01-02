using Crm.Clients.Contracts;
using Crm.Clients.Domain.Privacy;
using FluentValidation;

namespace Crm.Clients.Application.Privacy;

public sealed class DataRequestRequestValidator : AbstractValidator<DataRequestRequest>
{
    public DataRequestRequestValidator()
    {
        RuleFor(x => x.Type).Must(Rules.IsName<DataRequestType>).WithMessage("Choose what the person asked for.");
        RuleFor(x => x.PersonName).NotEmpty().WithMessage("Enter the person's name.").MaximumLength(DataRequest.PersonMaxLength);
        RuleFor(x => x.CompanyId).NotEmpty().WithMessage("Choose the company.");
        RuleFor(x => x.ReceivedOn).NotNull().WithMessage("Enter the date the request came in.");
        RuleFor(x => x.Details).NotEmpty().WithMessage("Describe the request.").MaximumLength(DataRequest.TextMaxLength);
    }
}

public sealed class CompleteDataRequestRequestValidator : AbstractValidator<CompleteDataRequestRequest>
{
    public CompleteDataRequestRequestValidator() =>
        RuleFor(x => x.Outcome).NotEmpty().WithMessage("Say what was done.").MaximumLength(DataRequest.TextMaxLength);
}

public sealed class ClientDataRequestValidator : AbstractValidator<ClientDataRequest>
{
    public ClientDataRequestValidator()
    {
        RuleFor(x => x.Type).Must(Rules.IsName<DataRequestType>).WithMessage("Choose what you would like us to do.");
        RuleFor(x => x.Details).NotEmpty().WithMessage("Tell us what you need.").MaximumLength(DataRequest.TextMaxLength);
    }
}
