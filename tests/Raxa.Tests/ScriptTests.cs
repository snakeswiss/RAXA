// SPDX-License-Identifier: GPL-2.0-or-later
using Raxa.Core;
using Raxa.Core.Formats;
using Xunit;

namespace Raxa.Tests;

public class ScriptTests
{
    const string Text = """
        if ($stage_050_int == 3) {
            $stage_040_byte = 2, $stage_041_byte = ($stage_040_byte + 1)
            command 'IRON_A' -p 100 -200 3000 -r 0 (90 * $1) 0 -e {
                proc_12 h123456:7 @3 "text" text:9
            }
        } elseif !$game_307_bit5 {
        } else {
            switch $2 {
                case 1 {
                    return 5
                }
                default {
                    print "\"a\"" 70000 63 -1 200 -300 5s
                }
            }
        }
        $stage_100_int[8, 2] = {
            command h2aae52 4
        }
        """;

    [Fact]
    public void TextComesBackTheSame()
    {
        var text = Text.Replace("!$game_307_bit5", "(!$game_307_bit5)"); var a = Gcl.Parse(text); var again = Gcl.Write(a); var b = Gcl.Parse(again); Assert.Equal(Gcx.EncodeAll(a), Gcx.EncodeAll(b)); Assert.Equal(again, Gcl.Write(b)); Assert.Contains("'IRON_A'", again); Assert.Contains("elseif (!$game_307_bit5)", again);
    }

    [Theory]
    [InlineData("if (1 == 1) {\n x 5 }")]
    [InlineData("command h12 -p 1 }")]
    [InlineData("$stage_10_int = ")]
    [InlineData("print \"open")]
    [InlineData("command 99999999999")]
    public void MistakesNameTheLine(string s) => Assert.Contains("line", Assert.Throws<MapError>(() => Gcl.Parse(s)).Message);

    [Fact]
    public void RoutesComeBackTheSame()
    {
        var l = new List<ColRoute> { new() { Name = 0x52A001, Kind = 4, Stops = [new() { Pos = new(1, 2, 3), Look = new(4, 5, 6), Act = 2, Move = 3, Time = -1, Turn = -16384 }, new() { Pos = new(10, 20, 30) }] }, new() { Name = 0x52A002, Stops = [new()] } };
        var g = new Geom(Geom.Blank([new ColPlace { Name = 5 }]).Data); var b = new Geom(g.Build([new ColFace { V = [new(0, 0, 0), new(0, 0, 3000), new(3000, 0, 0)], Mat = 0x12000001 }], [], [], [], [Hash.Str24("CONC_A")], null, new() { Paths = l }));
        Assert.Equal(2, b.Paths.Count); Assert.Equal(l[0].Stops, b.Paths[0].Stops); Assert.Equal(4, b.Paths[0].Kind); Assert.Equal(0x52A002u, b.Paths[1].Name);
    }
}
