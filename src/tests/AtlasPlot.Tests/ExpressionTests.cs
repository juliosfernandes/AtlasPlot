using System;
using AtlasPlot.Expressions;
using Xunit;

namespace AtlasPlot.Tests
{
    public class ExpressionTests
    {
        private static double At(string text, double x, double y)
        {
            return AlgebraicParser.Compile(text)(x, y);
        }

        [Theory]
        [InlineData("1 + 2 * 3", 7)]
        [InlineData("(1 + 2) * 3", 9)]
        [InlineData("2^3^2", 512)]
        [InlineData("-2^2", -4)]
        [InlineData("2^-1", 0.5)]
        [InlineData("2^-1 * 6", 3)]
        [InlineData("-3 * -2", 6)]
        [InlineData("--5", 5)]
        [InlineData("4 - -2^2", 8)]
        [InlineData("10 - 4 - 3", 3)]
        [InlineData("8 / 4 / 2", 1)]
        [InlineData("1.5e2", 150)]
        public void Numbers_and_precedence(string text, double expected)
        {
            Assert.Equal(expected, At(text, 0, 0), 10);
        }

        [Fact]
        public void Variables_and_functions()
        {
            Assert.Equal(5, At("sqrt(x^2 + y^2)", 3, 4), 10);
            Assert.Equal(Math.Sin(0.3) * Math.Exp(0.7), At("sin(x) * exp(y)", 0.3, 0.7), 10);
        }

        [Theory]
        [InlineData("1 +")]
        [InlineData("(x")]
        [InlineData("nope(x)")]
        [InlineData("x y z)")]
        [InlineData("")]
        public void Errors_are_reported(string text)
        {
            Assert.ThrowsAny<Exception>(() => At(text, 1, 1));
        }
    }
}
