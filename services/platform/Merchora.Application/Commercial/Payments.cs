using Merchora.Application;

namespace Merchora.Application.Rehearsal;

public enum TestPaymentAction { Authorize, Decline, Capture, Void, Refund }
public sealed record TestPayment(Guid Order,int OrderRevision,decimal Amount,string Currency,string Status,int Revision);

public sealed partial class CommercialSandbox
{
    private readonly Dictionary<Guid,TestPayment> payments=[];
    public TestPayment? Payment(StoreScope current,Guid order)
    {
        lock(gate)return current==scope?payments.GetValueOrDefault(order):null;
    }

    public CommandReceipt? Process(StoreScope current,Guid operation,PreviewReceipt order,TestPaymentAction action,
        int expectedRevision,decimal amount,string currency)
    {
        if(order.Revision<1 || currency!=order.Currency || amount!=(order.Quote??order.Total) ||
            amount<=0 || amount>999999999999m || !Merchora.Domain.StoreConfigurationInput.Currencies.Split(' ').Contains(currency) ||
            decimal.Round(amount,Pricing.Digits(currency))!=amount)return null;
        return Apply(current,operation,"payment."+action,order.Id,
            new {order.Revision,order.Status,expectedRevision,amount,currency},()=>{
            var prior=payments.GetValueOrDefault(order.Id);
            if(settlements.ContainsKey(order.Id) || expectedRevision!=(prior?.Revision??0) || prior!=null &&
                (prior.Currency!=currency || prior.Amount!=amount || prior.OrderRevision>order.Revision))return false;
            var status=(action,prior?.Status,order.Status) switch
            {
                (TestPaymentAction.Authorize,null or "Declined","Accepted")=>"Authorized",
                (TestPaymentAction.Decline,null or "Declined","Accepted")=>"Declined",
                (TestPaymentAction.Void,"Authorized","Accepted" or "Cancelled")=>"Voided",
                (TestPaymentAction.Capture,"Authorized","Accepted") when prior!.OrderRevision==order.Revision=>"Captured",
                (TestPaymentAction.Refund,"Captured","Paid (mock)" or "Packing" or "Refunded (mock)")=>"Refunded",
                _=>null
            };
            if(status==null)return false;
            payments[order.Id]=new(order.Id,order.Revision,amount,currency,status,expectedRevision+1);
            return true;
        });
    }
}
