namespace WS.Common.Core
{
    public abstract class RequestBase
    {
        public int? Skip { get; set; }
        public int? Take { get; set; }
    }
}