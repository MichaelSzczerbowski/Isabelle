using System;
using System.Linq;
using System.Threading;
using IslandPlayer;
using Xunit;

namespace Isabelle.Tests
{
    /// <summary>Szybkie testy uruchamiane przed każdą wersją (GitHub Actions) - łapią proste pomyłki, zanim trafią do ludzi.</summary>
    public class BasicTests
    {
        [Theory]
        [InlineData("Taco Hemingway", "Taco Hemingway")]
        [InlineData("Quebonafide, Taco Hemingway", "Quebonafide")]
        [InlineData("Mata & Pezet", "Mata")]
        [InlineData("Drake feat. Rihanna", "Drake")]
        [InlineData("Sanah ft. Vito Bambino", "Sanah")]
        [InlineData("Daft Punk - Topic", "Daft Punk")]
        [InlineData("TaylorSwiftVEVO", "TaylorSwift")]
        [InlineData("", "")]
        public void MainArtist_takes_the_first_artist(string input, string expected)
        {
            Assert.Equal(expected, ListeningHistory.MainArtist(input));
        }

        [Fact]
        public void Hotkeys_have_unique_ids_keys_and_defaults()
        {
            Assert.Equal(Hotkey.Actions.Length, Hotkey.Actions.Select(a => a.id).Distinct().Count());
            Assert.Equal(Hotkey.Actions.Length, Hotkey.Actions.Select(a => a.key).Distinct().Count());
            Assert.Equal(Hotkey.Actions.Length, Hotkey.Actions.Select(a => a.def).Distinct().Count());
            foreach (var a in Hotkey.Actions) Assert.Equal(a.def, Hotkey.Default(a.key));
        }

        [Fact]
        public void Version_is_set()
        {
            Assert.True(UpdateService.Current >= new Version(1, 0, 0));
        }

        [Fact]
        public void Library_icons_draw_without_errors()
        {
            // rysowanie WPF wymaga wątku STA
            Exception error = null;
            var t = new Thread(() =>
            {
                try
                {
                    foreach (var kind in new[] { "all", "liked", "top", "new", "old", "playlist", "add", "import" })
                    {
                        var el = LibIcons.Glyph(kind, 24, System.Windows.Media.Brushes.White);
                        Assert.NotNull(el);
                    }
                }
                catch (Exception ex) { error = ex; }
            });
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
            t.Join();
            Assert.Null(error);
        }
    }
}
