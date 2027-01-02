using Merchora.CustomerFixture;
static class FixtureChecks
{
    public static async Task Run()
    {
        var book=new Book(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"catalog.json")));
        static int Code(IResult result)=>((IStatusCodeHttpResult)result).StatusCode??0;
        static void Require(bool ok){if(!ok)throw new InvalidOperationException("Customer fixture check failed.");}
        var profiles=new Profiles("sample");
        Require(Code(profiles.Save("one",new(0,"Explorer","Demo office")))==200);
        Require(Code(profiles.Save("one",new(0,"Traveler","Demo home")))==409);
        Require(Code(profiles.Save("two",new(0,"Traveler","Demo home")))==200);
        Require(Code(profiles.Save("two",new(1,"Traveler","Real address")))==400);
        var a=new Request(Guid.NewGuid(),"Demo home",[new Pick("mug-s",1200,3)]);
        var b=a with {Id=Guid.NewGuid()};
        var results=await Task.WhenAll(new[]{a,b}.Select(r=>Task.Run(()=>(r,Code(book.Place("one",r))))));
        var winner=results.Single(pair=>pair.Item2==200).r;
        Require(results.Count(pair=>pair.Item2==409)==1);
        Require(Code(book.Place("one",winner))==200);
        Require(Code(book.Place("one",winner with {Address="Demo office"}))==409);
        Require(Code(book.Move("other",new(winner.Id,1,"cancel")))==404);
        Require(Code(book.Move("one",new(winner.Id,1,"cancel")))==200);
        Require(Code(book.Move("one",new(winner.Id,1,"cancel")))==409);
        Require(Code(book.Place("other",a))==200);
        Require(Code(book.Place("one",new(Guid.NewGuid(),"Demo home",[new("mug-s",1,1)])))==409);
        Require(Code(book.Place("one",new(Guid.NewGuid(),"Demo home",[new("mug-s",1200,1),new("tote",1800,1)])))==409);
        var pre=new Request(Guid.NewGuid(),"Demo office",[new("tray",2400,1)]);
        Require(Code(book.Place("one",pre))==200);
        Require(Code(book.Move("one",new(pre.Id,1,"accept")))==409);
        var revision=1;
        foreach(var action in new[]{"simulate-quote","accept","simulate-ship","simulate-delivery"})
            Require(Code(book.Move("one",new(pre.Id,revision++,action)))==200);
        Require(Code(book.Move("one",new(pre.Id,revision,"cancel")))==409);
        Require(Code(book.Move("other",new(pre.Id,revision,"read")))==404);
        Require(Code(book.Move("one",new(pre.Id,1,"read")))==409);
        Require(Code(book.Move("one",new(pre.Id,revision,"read")))==200);
        Console.WriteLine("Customer reservation, replay, price, store, identity and fulfilment checks passed.");
    }
}
