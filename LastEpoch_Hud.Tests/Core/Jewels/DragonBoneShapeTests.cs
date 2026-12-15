using System.Linq;
using System.Numerics;
using LastEpoch_Hud.Scripts.Core.Uhkeiros;
using Xunit;

namespace LastEpoch_Hud.Tests.Core.Jewels;

public class DragonBoneShapeTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void ABoneStandsAboutOneUnitTallAndReachesBelowTheGround(int kind)
    {
        var shape = new DragonBoneShape(kind);

        Assert.InRange(shape.Points.Max(point => point.Y), .7f, 1.15f);
        Assert.InRange(shape.Points.Min(point => point.Y), -.3f, -.05f);
        Assert.All(shape.Triangles, index => Assert.InRange(index, 0, shape.Points.Length - 1));
        Assert.All(shape.Normals, normal => Assert.InRange(normal.Length(), .99f, 1.01f));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void ShatteredItComesApartIntoPiecesThatMakeUpTheWholeBone(int kind)
    {
        var shape = new DragonBoneShape(kind);

        var pieces = Enumerable.Range(0, DragonBoneShape.Pieces).Select(shape.Break).ToArray();

        int outer = 0;
        foreach (var piece in pieces)
        {
            Assert.All(piece.Triangles, index => Assert.InRange(index, 0, piece.Points.Length - 1));
            for (int i = 0; i < piece.Points.Length; i++)
                if (!piece.Inside[i])
                    Assert.True(Vector3.Distance(piece.Points[i] + piece.Centre, shape.Points[piece.Source[i]]) < 1e-4f);
            outer += Enumerable.Range(0, piece.Triangles.Length / 3).Count(t => !piece.Inside[piece.Triangles[t * 3]]);
        }
        Assert.Equal(shape.Triangles.Length / 3, outer);
    }

    [Fact]
    public void ItsColoursAreValidAndFollowTheLight()
    {
        var shape = new DragonBoneShape(0);

        var left = shape.Shade(new Vector3(-1f, 0f, 0f));
        var right = shape.Shade(new Vector3(1f, 0f, 0f));

        Assert.All(left, colour => Assert.InRange(colour.X, 0f, 1f));
        Assert.NotEqual(left, right);
    }
}
