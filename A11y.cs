using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace IslandPlayer
{
    /// <summary>
    /// Dostępność dla własnych przycisków (kafelki, „pigułki”, wiersze): można do nich dojść klawiszem Tab,
    /// włączyć Enterem albo spacją, czytnik ekranu (Narrator, NVDA) czyta ich nazwę, a zaznaczenie z klawiatury
    /// widać jako jasną obwódkę.
    /// </summary>
    public static class A11y
    {
        private static readonly Style FocusRing = BuildFocusRing();

        private static Style BuildFocusRing()
        {
            var tpl = new ControlTemplate();
            var f = new FrameworkElementFactory(typeof(Border));
            f.SetValue(Border.BorderBrushProperty, new SolidColorBrush(Color.FromArgb(230, 255, 255, 255)));
            f.SetValue(Border.BorderThicknessProperty, new Thickness(2));
            f.SetValue(Border.CornerRadiusProperty, new CornerRadius(10));
            f.SetValue(FrameworkElement.MarginProperty, new Thickness(-3));
            tpl.VisualTree = f;
            var st = new Style();
            st.Setters.Add(new Setter(Control.TemplateProperty, tpl));
            st.Seal();
            return st;
        }

        /// <summary>Robi z elementu „przycisk” dla klawiatury i czytnika ekranu.</summary>
        public static T Make<T>(T el, string name, Action invoke) where T : FrameworkElement
        {
            if (el == null) return el;
            el.Focusable = true;
            KeyboardNavigation.SetIsTabStop(el, true);
            el.FocusVisualStyle = FocusRing;
            if (!string.IsNullOrWhiteSpace(name)) AutomationProperties.SetName(el, name);
            if (invoke != null)
                el.KeyDown += (s, e) =>
                {
                    if (e.Key == Key.Enter || e.Key == Key.Space) { e.Handled = true; invoke(); }
                };
            return el;
        }

        /// <summary>Większy tekst (Ustawienia → Dostępność): całe okno w powiększeniu.</summary>
        public static void ApplyTextScale(Window w)
        {
            if (w?.Content is FrameworkElement root)
            {
                double k = App.Config.TextScale;
                root.LayoutTransform = Math.Abs(k - 1) < 0.01 ? Transform.Identity : new ScaleTransform(k, k);
                if (k > 1.01 && double.IsNaN(w.Width) == false && w.SizeToContent == SizeToContent.Manual)
                {
                    w.Width *= k;
                    w.Height *= k;
                }
            }
        }

        /// <summary>Czy Windows ma włączony wysoki kontrast albo użytkownik wybrał go w Isabelle.</summary>
        public static bool HighContrast => SystemParameters.HighContrast || App.Config.HighContrast;
    }
}
