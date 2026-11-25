namespace WS.WEB.Modules.Help
{
    public partial class HelpCenterPage
    {
        private Common.Enums.Platform? CurrentPlatform;
        private bool DarkMode;

        protected override async Task OnAfterRenderAsync(bool firstRender)
        {
            if (firstRender)
            {
                CurrentPlatform = await AppStateStatic.GetPlatform(JsRuntime, Cts.Token);
            }
        }

        private async Task FeedbackClick()
        {
            try
            {
                await JsRuntime.Window().InvokeVoidAsync("eval", Cts.Token, "uj && uj.open();");
            }
            catch (Exception ex)
            {
                await ProcessException(ex);
            }
        }

        private async Task ShowCacheClick()
        {
            try
            {
                await JsRuntime.Utils().ShowCache(Cts.Token);
            }
            catch (Exception ex)
            {
                await ProcessException(ex);
            }
        }

        private void ShowConsole()
        {
            Navigation.NavigateTo("w2n://console-screen");
        }

        private async Task ClearCacheClick()
        {
            try
            {
                await JsRuntime.Utils().ClearAllStorage();
            }
            catch (Exception ex)
            {
                await ProcessException(ex);
            }
        }

        private void AppLanguageClick(AppLanguage lang)
        {
            Navigation.NavigateTo($"/{lang}/help", forceLoad: true);
        }
    }
}
