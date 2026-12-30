namespace Apoptosis.Tests;

public class GroundTests
{
	// What the original ArenaBuilder.getFloorY answers.
	[Theory]
	[InlineData("heart", 0, 0, 5.676834)]
	[InlineData("heart", 12, -9, 5.317909)]
	[InlineData("heart", -150, 30, 8.154812)]
	[InlineData("heart", 70, -120, 0.728353)]
	[InlineData("heart", -30, 90, 9.143909)]
	[InlineData("heart", 160, 200, 11.095534)]
	[InlineData("lungs", 0, 0, 5.498729)]
	[InlineData("lungs", 12, -9, 2.343455)]
	[InlineData("lungs", -150, 30, 0.004191)]
	[InlineData("lungs", 70, -120, 3.795784)]
	[InlineData("lungs", -30, 90, 9.927101)]
	[InlineData("lungs", 160, 200, 12.343979)]
	[InlineData("liver", 0, 0, 4.497989)]
	[InlineData("liver", 12, -9, 4.071313)]
	[InlineData("liver", -150, 30, 4.235642)]
	[InlineData("liver", 70, -120, 2.615639)]
	[InlineData("liver", -30, 90, 15.044281)]
	[InlineData("liver", 160, 200, 5.086266)]
	public void Floor_is_as_high_as_in_the_original(string stage, double x, double z, double y) => Assert.Equal(y, Ground.FloorY(stage, x, z), 1e-6);
}
