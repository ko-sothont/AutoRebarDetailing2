using AutoRebarDetailing.Commands;
using Nice3point.Revit.Toolkit.External;

namespace AutoRebarDetailing
{
    /// <summary>
    ///     Application entry point
    /// </summary>
    [UsedImplicitly]
    public class Application : ExternalApplication
    {
        public override void OnStartup()
        {
            var panel = Application.CreatePanel("ShopDrawing", "Rebar Tools");
            panel.AddPushButton<StartupCommand>("Auto\nDetailing")
                 .SetToolTip("Rải Bending Detail cho cả Assembly chỉ với 1 click.");
        }

        private void CreateRibbon()
        {
            var panel = Application.CreatePanel("Commands", "AutoRebarDetailing");

            panel.AddPushButton<StartupCommand>("Execute")
                .SetImage("/AutoRebarDetailing;component/Resources/Icons/RibbonIcon16.png")
                .SetLargeImage("/AutoRebarDetailing;component/Resources/Icons/RibbonIcon32.png");
        }
    }
}