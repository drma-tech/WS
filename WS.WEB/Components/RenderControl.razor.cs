using Microsoft.AspNetCore.Components;

namespace WS.WEB.Components
{
    public partial class RenderControl<T>
    {
        [Parameter][EditorRequired] public RenderControlState<T> State { get; set; } = null!;
        [Parameter][EditorRequired] public RenderFragment<T> ChildContent { get; set; } = null!;
        [Parameter] public RenderFragment<T?>? EmptyFragment { get; set; }

        [Parameter] public string? Class { get; set; }
        [Parameter] public string? LoadingHeight { get; set; } = "100px";

        [Parameter] public bool PrivateFeature { get; set; }
        [Parameter] public bool IsAuthenticated { get; set; }

        [Parameter] public bool PremiumFeature { get; set; }
        [Parameter] public bool IsPremium { get; set; }

        [Parameter] public bool HideIfEmpty { get; set; }

        protected override void OnInitialized()
        {
            State.OnStateChanged += StateHasChanged;
        }
    }
}