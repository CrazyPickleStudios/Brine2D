using System.Numerics;
using Brine2D.Input;
using FluentAssertions;
using NSubstitute;

namespace Brine2D.Tests.Input;

public class InputBindingTests
{
    private readonly IInputContext _input = Substitute.For<IInputContext>();

    public class KeyBindingTests : InputBindingTests
    {
        [Fact]
        public void IsDown_WhenKeyDown_ReturnsTrue()
        {
            _input.IsKeyDown(Key.Space).Returns(true);
            new KeyBinding(Key.Space).IsDown(_input).Should().BeTrue();
        }

        [Fact]
        public void IsDown_WhenKeyUp_ReturnsFalse()
        {
            _input.IsKeyDown(Key.Space).Returns(false);
            new KeyBinding(Key.Space).IsDown(_input).Should().BeFalse();
        }

        [Fact]
        public void IsPressed_DelegatesToContext()
        {
            _input.IsKeyPressed(Key.A).Returns(true);
            new KeyBinding(Key.A).IsPressed(_input).Should().BeTrue();
        }

        [Fact]
        public void IsReleased_DelegatesToContext()
        {
            _input.IsKeyReleased(Key.A).Returns(true);
            new KeyBinding(Key.A).IsReleased(_input).Should().BeTrue();
        }

        [Fact]
        public void ReadValue_ReturnsOneWhenDown()
        {
            _input.IsKeyDown(Key.W).Returns(true);
            new KeyBinding(Key.W).ReadValue(_input).Should().Be(1f);
        }

        [Fact]
        public void ReadValue_ReturnsZeroWhenUp()
        {
            _input.IsKeyDown(Key.W).Returns(false);
            new KeyBinding(Key.W).ReadValue(_input).Should().Be(0f);
        }

        [Fact]
        public void Equality_SameKey_AreEqual()
        {
            var a = new KeyBinding(Key.Space);
            var b = new KeyBinding(Key.Space);
            a.Should().Be(b);
        }

        [Fact]
        public void Equality_DifferentKey_AreNotEqual()
        {
            new KeyBinding(Key.A).Should().NotBe(new KeyBinding(Key.B));
        }
    }

    public class KeyAxisBindingTests : InputBindingTests
    {
        [Fact]
        public void ReadValue_PositiveOnly_ReturnsOne()
        {
            _input.IsKeyDown(Key.D).Returns(true);
            _input.IsKeyDown(Key.A).Returns(false);
            new KeyAxisBinding(Key.D, Key.A).ReadValue(_input).Should().Be(1f);
        }

        [Fact]
        public void ReadValue_NegativeOnly_ReturnsNegativeOne()
        {
            _input.IsKeyDown(Key.D).Returns(false);
            _input.IsKeyDown(Key.A).Returns(true);
            new KeyAxisBinding(Key.D, Key.A).ReadValue(_input).Should().Be(-1f);
        }

        [Fact]
        public void ReadValue_BothDown_ReturnsZero()
        {
            _input.IsKeyDown(Key.D).Returns(true);
            _input.IsKeyDown(Key.A).Returns(true);
            new KeyAxisBinding(Key.D, Key.A).ReadValue(_input).Should().Be(0f);
        }

        [Fact]
        public void ReadValue_NeitherDown_ReturnsZero()
        {
            _input.IsKeyDown(Key.D).Returns(false);
            _input.IsKeyDown(Key.A).Returns(false);
            new KeyAxisBinding(Key.D, Key.A).ReadValue(_input).Should().Be(0f);
        }

        [Fact]
        public void IsDown_EitherKey_ReturnsTrue()
        {
            _input.IsKeyDown(Key.D).Returns(false);
            _input.IsKeyDown(Key.A).Returns(true);
            new KeyAxisBinding(Key.D, Key.A).IsDown(_input).Should().BeTrue();
        }

        [Fact]
        public void IsDown_NeitherKey_ReturnsFalse()
        {
            new KeyAxisBinding(Key.D, Key.A).IsDown(_input).Should().BeFalse();
        }

        [Fact]
        public void IsPressed_EitherKey_ReturnsTrue()
        {
            _input.IsKeyPressed(Key.A).Returns(true);
            new KeyAxisBinding(Key.D, Key.A).IsPressed(_input).Should().BeTrue();
        }

        [Fact]
        public void IsReleased_EitherKey_ReturnsTrue()
        {
            _input.IsKeyReleased(Key.D).Returns(true);
            new KeyAxisBinding(Key.D, Key.A).IsReleased(_input).Should().BeTrue();
        }
    }

    public class CompositeKeyBindingTests : InputBindingTests
    {
        [Fact]
        public void Constructor_LessThanTwoKeys_Throws()
        {
            var act = () => new CompositeKeyBinding(Key.A);
            act.Should().Throw<ArgumentException>();
        }

        [Fact]
        public void Constructor_NullKeys_Throws()
        {
            var act = () => new CompositeKeyBinding(null!);
            act.Should().Throw<ArgumentNullException>();
        }

        [Fact]
        public void IsDown_AllKeysDown_ReturnsTrue()
        {
            _input.IsKeyDown(Key.LeftControl).Returns(true);
            _input.IsKeyDown(Key.S).Returns(true);
            new CompositeKeyBinding(Key.LeftControl, Key.S).IsDown(_input).Should().BeTrue();
        }

        [Fact]
        public void IsDown_OneKeyUp_ReturnsFalse()
        {
            _input.IsKeyDown(Key.LeftControl).Returns(true);
            _input.IsKeyDown(Key.S).Returns(false);
            new CompositeKeyBinding(Key.LeftControl, Key.S).IsDown(_input).Should().BeFalse();
        }

        [Fact]
        public void IsPressed_FinalKeyCompletesCombo_ReturnsTrue()
        {
            _input.IsKeyDown(Key.LeftControl).Returns(true);
            _input.IsKeyPressed(Key.LeftControl).Returns(false);
            _input.IsKeyDown(Key.S).Returns(true);
            _input.IsKeyPressed(Key.S).Returns(true);
            new CompositeKeyBinding(Key.LeftControl, Key.S).IsPressed(_input).Should().BeTrue();
        }

        [Fact]
        public void IsPressed_NoKeyPressedThisFrame_ReturnsFalse()
        {
            _input.IsKeyDown(Key.LeftControl).Returns(true);
            _input.IsKeyDown(Key.S).Returns(true);
            new CompositeKeyBinding(Key.LeftControl, Key.S).IsPressed(_input).Should().BeFalse();
        }

        [Fact]
        public void IsPressed_KeyPressedButOtherNotDown_ReturnsFalse()
        {
            _input.IsKeyPressed(Key.S).Returns(true);
            _input.IsKeyDown(Key.LeftControl).Returns(false);
            new CompositeKeyBinding(Key.LeftControl, Key.S).IsPressed(_input).Should().BeFalse();
        }

        [Fact]
        public void IsReleased_OneKeyReleasedWhileOtherDown_ReturnsTrue()
        {
            _input.IsKeyReleased(Key.S).Returns(true);
            _input.IsKeyDown(Key.LeftControl).Returns(true);
            new CompositeKeyBinding(Key.LeftControl, Key.S).IsReleased(_input).Should().BeTrue();
        }

        [Fact]
        public void IsReleased_KeyReleasedButOtherAlsoUp_ReturnsFalse()
        {
            _input.IsKeyReleased(Key.S).Returns(true);
            _input.IsKeyDown(Key.LeftControl).Returns(false);
            new CompositeKeyBinding(Key.LeftControl, Key.S).IsReleased(_input).Should().BeFalse();
        }

        [Fact]
        public void ReadValue_AllDown_ReturnsOne()
        {
            _input.IsKeyDown(Key.LeftControl).Returns(true);
            _input.IsKeyDown(Key.S).Returns(true);
            new CompositeKeyBinding(Key.LeftControl, Key.S).ReadValue(_input).Should().Be(1f);
        }

        [Fact]
        public void ReadValue_NotAllDown_ReturnsZero()
        {
            _input.IsKeyDown(Key.LeftControl).Returns(true);
            new CompositeKeyBinding(Key.LeftControl, Key.S).ReadValue(_input).Should().Be(0f);
        }

        [Fact]
        public void Equality_SameKeys_AreEqual()
        {
            var a = new CompositeKeyBinding(Key.LeftControl, Key.S);
            var b = new CompositeKeyBinding(Key.LeftControl, Key.S);
            a.Should().Be(b);
            a.GetHashCode().Should().Be(b.GetHashCode());
        }

        [Fact]
        public void Equality_DifferentKeys_AreNotEqual()
        {
            var a = new CompositeKeyBinding(Key.LeftControl, Key.S);
            var b = new CompositeKeyBinding(Key.LeftControl, Key.A);
            a.Should().NotBe(b);
        }

        [Fact]
        public void Equality_DifferentOrder_AreNotEqual()
        {
            var a = new CompositeKeyBinding(Key.LeftControl, Key.S);
            var b = new CompositeKeyBinding(Key.S, Key.LeftControl);
            a.Should().NotBe(b);
        }

        [Fact]
        public void Equality_Null_IsNotEqual()
        {
            var a = new CompositeKeyBinding(Key.LeftControl, Key.S);
            a.Equals((CompositeKeyBinding?)null).Should().BeFalse();
        }
    }

    public class MouseButtonBindingTests : InputBindingTests
    {
        [Fact]
        public void IsDown_DelegatesToContext()
        {
            _input.IsMouseButtonDown(MouseButton.Left).Returns(true);
            new MouseButtonBinding(MouseButton.Left).IsDown(_input).Should().BeTrue();
        }

        [Fact]
        public void IsPressed_DelegatesToContext()
        {
            _input.IsMouseButtonPressed(MouseButton.Right).Returns(true);
            new MouseButtonBinding(MouseButton.Right).IsPressed(_input).Should().BeTrue();
        }

        [Fact]
        public void IsReleased_DelegatesToContext()
        {
            _input.IsMouseButtonReleased(MouseButton.Middle).Returns(true);
            new MouseButtonBinding(MouseButton.Middle).IsReleased(_input).Should().BeTrue();
        }

        [Fact]
        public void ReadValue_ReturnsOneWhenDown()
        {
            _input.IsMouseButtonDown(MouseButton.Left).Returns(true);
            new MouseButtonBinding(MouseButton.Left).ReadValue(_input).Should().Be(1f);
        }
    }

    public class GamepadButtonBindingTests : InputBindingTests
    {
        [Fact]
        public void IsDown_DelegatesToContext()
        {
            _input.IsGamepadButtonDown(GamepadButton.A, 0).Returns(true);
            new GamepadButtonBinding(GamepadButton.A).IsDown(_input).Should().BeTrue();
        }

        [Fact]
        public void IsDown_UsesGamepadIndex()
        {
            _input.IsGamepadButtonDown(GamepadButton.A, 1).Returns(true);
            new GamepadButtonBinding(GamepadButton.A, 1).IsDown(_input).Should().BeTrue();
        }

        [Fact]
        public void ReadValue_ReturnsOneWhenDown()
        {
            _input.IsGamepadButtonDown(GamepadButton.A, 0).Returns(true);
            new GamepadButtonBinding(GamepadButton.A).ReadValue(_input).Should().Be(1f);
        }
    }

    public class GamepadButtonAxisBindingTests : InputBindingTests
    {
        private static GamepadButtonAxisBinding Horizontal(int index = 0) =>
            new(GamepadButton.DPadRight, GamepadButton.DPadLeft, index);

        [Fact]
        public void ReadValue_PositiveOnly_ReturnsOne()
        {
            _input.IsGamepadButtonDown(GamepadButton.DPadRight, 0).Returns(true);
            Horizontal().ReadValue(_input).Should().Be(1f);
        }

        [Fact]
        public void ReadValue_NegativeOnly_ReturnsNegativeOne()
        {
            _input.IsGamepadButtonDown(GamepadButton.DPadLeft, 0).Returns(true);
            Horizontal().ReadValue(_input).Should().Be(-1f);
        }

        [Fact]
        public void ReadValue_BothDown_ReturnsZero()
        {
            _input.IsGamepadButtonDown(GamepadButton.DPadRight, 0).Returns(true);
            _input.IsGamepadButtonDown(GamepadButton.DPadLeft, 0).Returns(true);
            Horizontal().ReadValue(_input).Should().Be(0f);
        }

        [Fact]
        public void ReadValue_NeitherDown_ReturnsZero()
        {
            Horizontal().ReadValue(_input).Should().Be(0f);
        }

        [Fact]
        public void IsDown_EitherButton_ReturnsTrue()
        {
            _input.IsGamepadButtonDown(GamepadButton.DPadLeft, 0).Returns(true);
            Horizontal().IsDown(_input).Should().BeTrue();
        }

        [Fact]
        public void IsDown_NeitherButton_ReturnsFalse()
        {
            Horizontal().IsDown(_input).Should().BeFalse();
        }

        [Fact]
        public void IsPressed_EitherButton_ReturnsTrue()
        {
            _input.IsGamepadButtonPressed(GamepadButton.DPadLeft, 0).Returns(true);
            Horizontal().IsPressed(_input).Should().BeTrue();
        }

        [Fact]
        public void IsReleased_EitherButton_ReturnsTrue()
        {
            _input.IsGamepadButtonReleased(GamepadButton.DPadRight, 0).Returns(true);
            Horizontal().IsReleased(_input).Should().BeTrue();
        }

        [Fact]
        public void ReadValue_UsesGamepadIndex()
        {
            _input.IsGamepadButtonDown(GamepadButton.DPadRight, 1).Returns(true);

            Horizontal(1).ReadValue(_input).Should().Be(1f);
            Horizontal(0).ReadValue(_input).Should().Be(0f);
        }

        [Fact]
        public void DPadX_RightIsPositiveAndLeftIsNegative()
        {
            _input.IsGamepadButtonDown(GamepadButton.DPadRight, 0).Returns(true);
            GamepadButtonAxisBinding.DPadX().ReadValue(_input).Should().Be(1f);

            _input.IsGamepadButtonDown(GamepadButton.DPadRight, 0).Returns(false);
            _input.IsGamepadButtonDown(GamepadButton.DPadLeft, 0).Returns(true);
            GamepadButtonAxisBinding.DPadX().ReadValue(_input).Should().Be(-1f);
        }

        [Fact]
        public void DPadY_DownIsPositiveToMatchStickY()
        {
            _input.IsGamepadButtonDown(GamepadButton.DPadDown, 0).Returns(true);
            GamepadButtonAxisBinding.DPadY().ReadValue(_input).Should().Be(1f);

            _input.IsGamepadButtonDown(GamepadButton.DPadDown, 0).Returns(false);
            _input.IsGamepadButtonDown(GamepadButton.DPadUp, 0).Returns(true);
            GamepadButtonAxisBinding.DPadY().ReadValue(_input).Should().Be(-1f);
        }

        [Fact]
        public void DPadX_UsesGamepadIndex()
        {
            _input.IsGamepadButtonDown(GamepadButton.DPadLeft, 2).Returns(true);

            GamepadButtonAxisBinding.DPadX(2).ReadValue(_input).Should().Be(-1f);
            GamepadButtonAxisBinding.DPadX().ReadValue(_input).Should().Be(0f);
        }

        [Fact]
        public void Equality_ComparesButtonsAndIndex()
        {
            Horizontal().Should().Be(GamepadButtonAxisBinding.DPadX());
            Horizontal(1).Should().NotBe(Horizontal(0));
        }

        [Fact]
        public void InputAction_CombinesKeysStickAndDPad_AnySourceDrivesTheAxis()
        {
            var moveX = new InputAction("MoveX",
                new KeyAxisBinding(Key.D, Key.A),
                new GamepadStickBinding(GamepadStick.Left, GamepadStickAxis.X),
                GamepadButtonAxisBinding.DPadX());

            moveX.ReadValue(_input).Should().Be(0f);

            _input.IsGamepadButtonDown(GamepadButton.DPadLeft, 0).Returns(true);
            moveX.ReadValue(_input).Should().Be(-1f);
            moveX.IsDown(_input).Should().BeTrue();

            _input.IsGamepadButtonDown(GamepadButton.DPadLeft, 0).Returns(false);
            _input.IsKeyDown(Key.D).Returns(true);
            moveX.ReadValue(_input).Should().Be(1f);
        }
    }

    public class GamepadStickDirectionBindingTests : InputBindingTests
    {
        public GamepadStickDirectionBindingTests()
        {
            _input.GamepadDeadzone.Returns(0.2f);
        }

        [Theory]
        [InlineData(GamepadStick.Left, GamepadStickDirection.Left, GamepadAxis.LeftX, GamepadAxisDirection.Negative)]
        [InlineData(GamepadStick.Left, GamepadStickDirection.Right, GamepadAxis.LeftX, GamepadAxisDirection.Positive)]
        [InlineData(GamepadStick.Left, GamepadStickDirection.Up, GamepadAxis.LeftY, GamepadAxisDirection.Negative)]
        [InlineData(GamepadStick.Left, GamepadStickDirection.Down, GamepadAxis.LeftY, GamepadAxisDirection.Positive)]
        [InlineData(GamepadStick.Right, GamepadStickDirection.Left, GamepadAxis.RightX, GamepadAxisDirection.Negative)]
        [InlineData(GamepadStick.Right, GamepadStickDirection.Right, GamepadAxis.RightX, GamepadAxisDirection.Positive)]
        [InlineData(GamepadStick.Right, GamepadStickDirection.Up, GamepadAxis.RightY, GamepadAxisDirection.Negative)]
        [InlineData(GamepadStick.Right, GamepadStickDirection.Down, GamepadAxis.RightY, GamepadAxisDirection.Positive)]
        public void IsPressedAndIsReleased_AskTheContextForTheMappedAxisAndSign(
            GamepadStick stick, GamepadStickDirection direction, GamepadAxis axis, GamepadAxisDirection sign)
        {
            var binding = new GamepadStickDirectionBinding(stick, direction, 2);
            _input.IsGamepadAxisDirectionPressed(axis, sign, 2).Returns(true);
            _input.IsGamepadAxisDirectionReleased(axis, sign, 2).Returns(true);

            binding.IsPressed(_input).Should().BeTrue();
            binding.IsReleased(_input).Should().BeTrue();
        }

        [Fact]
        public void IsPressed_OppositeDirectionPressed_ReturnsFalse()
        {
            _input.IsGamepadAxisDirectionPressed(GamepadAxis.LeftX, GamepadAxisDirection.Positive, 0).Returns(true);

            new GamepadStickDirectionBinding(GamepadStick.Left, GamepadStickDirection.Left).IsPressed(_input).Should().BeFalse();
        }

        [Fact]
        public void ReadValue_PushedInDirection_ReturnsRescaledMagnitude()
        {
            _input.GetGamepadAxis(GamepadAxis.LeftX, 0).Returns(0.6f);

            new GamepadStickDirectionBinding(GamepadStick.Left, GamepadStickDirection.Right)
                .ReadValue(_input).Should().BeApproximately(0.5f, 0.0001f);
        }

        [Fact]
        public void ReadValue_PushedAgainstDirection_ReturnsZero()
        {
            _input.GetGamepadAxis(GamepadAxis.LeftX, 0).Returns(0.9f);

            new GamepadStickDirectionBinding(GamepadStick.Left, GamepadStickDirection.Left).ReadValue(_input).Should().Be(0f);
        }

        [Fact]
        public void ReadValue_NegativeDirections_AreReportedAsPositiveMagnitudes()
        {
            _input.GetGamepadAxis(GamepadAxis.LeftY, 0).Returns(-1f);

            new GamepadStickDirectionBinding(GamepadStick.Left, GamepadStickDirection.Up).ReadValue(_input).Should().Be(1f);
            new GamepadStickDirectionBinding(GamepadStick.Left, GamepadStickDirection.Down).ReadValue(_input).Should().Be(0f);
        }

        [Fact]
        public void ReadValue_InsideDeadzone_ReturnsZero()
        {
            _input.GetGamepadAxis(GamepadAxis.LeftX, 0).Returns(0.2f);

            new GamepadStickDirectionBinding(GamepadStick.Left, GamepadStickDirection.Right).ReadValue(_input).Should().Be(0f);
        }

        [Fact]
        public void ReadValue_FullDeadzone_ReturnsZeroInsteadOfDividingByZero()
        {
            _input.GamepadDeadzone.Returns(1f);
            _input.GetGamepadAxis(GamepadAxis.LeftX, 0).Returns(1f);

            new GamepadStickDirectionBinding(GamepadStick.Left, GamepadStickDirection.Right).ReadValue(_input).Should().Be(0f);
        }

        [Fact]
        public void IsDown_OnlyForThePushedDirection()
        {
            _input.GetGamepadAxis(GamepadAxis.LeftX, 0).Returns(0.9f);

            new GamepadStickDirectionBinding(GamepadStick.Left, GamepadStickDirection.Right).IsDown(_input).Should().BeTrue();
            new GamepadStickDirectionBinding(GamepadStick.Left, GamepadStickDirection.Left).IsDown(_input).Should().BeFalse();
        }

        [Fact]
        public void ReadValue_UsesGamepadIndex()
        {
            _input.GetGamepadAxis(GamepadAxis.LeftX, 1).Returns(1f);

            new GamepadStickDirectionBinding(GamepadStick.Left, GamepadStickDirection.Right, 1).ReadValue(_input).Should().Be(1f);
            new GamepadStickDirectionBinding(GamepadStick.Left, GamepadStickDirection.Right, 0).ReadValue(_input).Should().Be(0f);
        }

        [Fact]
        public void Equality_ComparesStickDirectionAndIndex()
        {
            new GamepadStickDirectionBinding(GamepadStick.Left, GamepadStickDirection.Left)
                .Should().Be(new GamepadStickDirectionBinding(GamepadStick.Left, GamepadStickDirection.Left));
            new GamepadStickDirectionBinding(GamepadStick.Left, GamepadStickDirection.Left)
                .Should().NotBe(new GamepadStickDirectionBinding(GamepadStick.Left, GamepadStickDirection.Right));
        }
    }

    public class GamepadPressThresholdBindingTests : InputBindingTests
    {
        public GamepadPressThresholdBindingTests()
        {
            _input.GamepadDeadzone.Returns(0.2f);
            _input.GamepadPressThreshold.Returns(0.5f);
        }

        [Theory]
        [InlineData(0.3f, false)]
        [InlineData(0.5f, false)]
        [InlineData(0.6f, true)]
        [InlineData(-0.6f, true)]
        [InlineData(-0.3f, false)]
        public void AxisBinding_IsDown_NeedsTheThresholdNotJustTheDeadzone(float value, bool expected)
        {
            _input.GetGamepadAxis(GamepadAxis.LeftX, 0).Returns(value);

            new GamepadAxisBinding(GamepadAxis.LeftX).IsDown(_input).Should().Be(expected);
        }

        [Fact]
        public void AxisBinding_ReadValue_StillStartsAtTheDeadzone()
        {
            _input.GetGamepadAxis(GamepadAxis.LeftX, 0).Returns(0.3f);

            new GamepadAxisBinding(GamepadAxis.LeftX).ReadValue(_input).Should().BeApproximately(0.125f, 0.0001f);
        }

        [Fact]
        public void AxisBinding_IsDown_Trigger_UsesTheDeadzone()
        {
            _input.GetGamepadAxis(GamepadAxis.LeftTrigger, 0).Returns(0.3f);

            new GamepadAxisBinding(GamepadAxis.LeftTrigger).IsDown(_input).Should().BeTrue();
        }

        [Fact]
        public void ThresholdBelowDeadzone_FallsBackToTheDeadzone()
        {
            _input.GamepadPressThreshold.Returns(0.05f);
            _input.GetGamepadAxis(GamepadAxis.LeftX, 0).Returns(0.1f);

            new GamepadAxisBinding(GamepadAxis.LeftX).IsDown(_input).Should().BeFalse();
        }

        [Fact]
        public void ThresholdNotImplemented_FallsBackToTheDeadzone()
        {
            _input.GamepadPressThreshold.Returns(0f);
            _input.GetGamepadAxis(GamepadAxis.LeftX, 0).Returns(0.3f);

            new GamepadAxisBinding(GamepadAxis.LeftX).IsDown(_input).Should().BeTrue();
        }

        [Theory]
        [InlineData(0.3f, false)]
        [InlineData(0.7f, true)]
        [InlineData(-0.7f, false)]
        public void DirectionBinding_IsDown_NeedsTheThreshold(float value, bool expected)
        {
            _input.GetGamepadAxis(GamepadAxis.LeftX, 0).Returns(value);

            new GamepadStickDirectionBinding(GamepadStick.Left, GamepadStickDirection.Right).IsDown(_input).Should().Be(expected);
        }

        [Fact]
        public void DirectionBinding_ReadValue_StillStartsAtTheDeadzone()
        {
            _input.GetGamepadAxis(GamepadAxis.LeftX, 0).Returns(0.3f);

            new GamepadStickDirectionBinding(GamepadStick.Left, GamepadStickDirection.Right)
                .ReadValue(_input).Should().BeApproximately(0.125f, 0.0001f);
        }

        [Fact]
        public void StickBinding_IsDown_NeedsTheThreshold()
        {
            var binding = new GamepadStickBinding(GamepadStick.Left, GamepadStickAxis.X);
            _input.GetGamepadLeftStick(0).Returns(new Vector2(0.2f, 0f));
            _input.GetGamepadAxis(GamepadAxis.LeftX, 0).Returns(0.3f);

            binding.IsDown(_input).Should().BeFalse();

            _input.GetGamepadLeftStick(0).Returns(new Vector2(0.6f, 0f));
            _input.GetGamepadAxis(GamepadAxis.LeftX, 0).Returns(0.8f);

            binding.IsDown(_input).Should().BeTrue();
        }

        [Fact]
        public void StickBinding_ReadValue_IsUnchanged()
        {
            _input.GetGamepadLeftStick(0).Returns(new Vector2(0.2f, 0f));

            new GamepadStickBinding(GamepadStick.Left, GamepadStickAxis.X).ReadValue(_input).Should().Be(0.2f);
        }
    }

    public class GamepadAxisBindingTests : InputBindingTests
    {
        [Fact]
        public void IsDown_AboveDeadzone_ReturnsTrue()
        {
            _input.GetGamepadAxis(GamepadAxis.LeftX, 0).Returns(0.5f);
            _input.GamepadDeadzone.Returns(0.15f);
            new GamepadAxisBinding(GamepadAxis.LeftX).IsDown(_input).Should().BeTrue();
        }

        [Fact]
        public void IsDown_BelowDeadzone_ReturnsFalse()
        {
            _input.GetGamepadAxis(GamepadAxis.LeftX, 0).Returns(0.1f);
            _input.GamepadDeadzone.Returns(0.15f);
            new GamepadAxisBinding(GamepadAxis.LeftX).IsDown(_input).Should().BeFalse();
        }

        [Fact]
        public void ReadValue_BelowDeadzone_ReturnsZero()
        {
            _input.GetGamepadAxis(GamepadAxis.LeftX, 0).Returns(0.1f);
            _input.GamepadDeadzone.Returns(0.15f);
            new GamepadAxisBinding(GamepadAxis.LeftX).ReadValue(_input).Should().Be(0f);
        }

        [Fact]
        public void ReadValue_FullPositive_ReturnsOne()
        {
            _input.GetGamepadAxis(GamepadAxis.LeftX, 0).Returns(1f);
            _input.GamepadDeadzone.Returns(0.15f);
            new GamepadAxisBinding(GamepadAxis.LeftX).ReadValue(_input).Should().Be(1f);
        }

        [Fact]
        public void ReadValue_FullNegative_ReturnsNegativeOne()
        {
            _input.GetGamepadAxis(GamepadAxis.LeftX, 0).Returns(-1f);
            _input.GamepadDeadzone.Returns(0.15f);
            new GamepadAxisBinding(GamepadAxis.LeftX).ReadValue(_input).Should().Be(-1f);
        }

        [Fact]
        public void ReadValue_MidRange_RescalesCorrectly()
        {
            _input.GamepadDeadzone.Returns(0.2f);
            _input.GetGamepadAxis(GamepadAxis.LeftX, 0).Returns(0.6f);

            float expected = (0.6f - 0.2f) / (1f - 0.2f);
            new GamepadAxisBinding(GamepadAxis.LeftX).ReadValue(_input).Should().BeApproximately(expected, 0.001f);
        }

        [Fact]
        public void ReadValue_NegativeMidRange_RescalesWithSign()
        {
            _input.GamepadDeadzone.Returns(0.2f);
            _input.GetGamepadAxis(GamepadAxis.LeftX, 0).Returns(-0.6f);

            float expected = -((0.6f - 0.2f) / (1f - 0.2f));
            new GamepadAxisBinding(GamepadAxis.LeftX).ReadValue(_input).Should().BeApproximately(expected, 0.001f);
        }

        [Fact]
        public void IsPressed_DelegatesToContext()
        {
            _input.IsGamepadAxisPressed(GamepadAxis.LeftX, 0).Returns(true);
            new GamepadAxisBinding(GamepadAxis.LeftX).IsPressed(_input).Should().BeTrue();
        }

        [Fact]
        public void IsReleased_DelegatesToContext()
        {
            _input.IsGamepadAxisReleased(GamepadAxis.LeftX, 0).Returns(true);
            new GamepadAxisBinding(GamepadAxis.LeftX).IsReleased(_input).Should().BeTrue();
        }
    }

    public class MouseScrollBindingTests : InputBindingTests
    {
        [Fact]
        public void IsDown_WhenScrolled_ReturnsTrue()
        {
            _input.ScrollWheelDelta.Returns(1.0f);
            new MouseScrollBinding().IsDown(_input).Should().BeTrue();
        }

        [Fact]
        public void IsDown_WhenNotScrolled_ReturnsFalse()
        {
            _input.ScrollWheelDelta.Returns(0f);
            new MouseScrollBinding().IsDown(_input).Should().BeFalse();
        }

        [Fact]
        public void ReadValue_ReturnsScrollDelta()
        {
            _input.ScrollWheelDelta.Returns(-2.5f);
            new MouseScrollBinding().ReadValue(_input).Should().Be(-2.5f);
        }

        [Fact]
        public void IsReleased_AlwaysFalse()
        {
            new MouseScrollBinding().IsReleased(_input).Should().BeFalse();
        }
    }

    public class MouseDeltaBindingTests : InputBindingTests
    {
        [Fact]
        public void ReadValue_X_ReturnsHorizontalDelta()
        {
            _input.MouseDelta.Returns(new System.Numerics.Vector2(5.5f, -3.0f));
            new MouseDeltaBinding(MouseDeltaAxis.X).ReadValue(_input).Should().Be(5.5f);
        }

        [Fact]
        public void ReadValue_Y_ReturnsVerticalDelta()
        {
            _input.MouseDelta.Returns(new System.Numerics.Vector2(5.5f, -3.0f));
            new MouseDeltaBinding(MouseDeltaAxis.Y).ReadValue(_input).Should().Be(-3.0f);
        }

        [Fact]
        public void IsDown_WhenDeltaNonZero_ReturnsTrue()
        {
            _input.MouseDelta.Returns(new System.Numerics.Vector2(1.0f, 0f));
            new MouseDeltaBinding(MouseDeltaAxis.X).IsDown(_input).Should().BeTrue();
        }

        [Fact]
        public void IsDown_WhenDeltaZero_ReturnsFalse()
        {
            _input.MouseDelta.Returns(System.Numerics.Vector2.Zero);
            new MouseDeltaBinding(MouseDeltaAxis.X).IsDown(_input).Should().BeFalse();
        }

        [Fact]
        public void IsReleased_AlwaysFalse()
        {
            new MouseDeltaBinding(MouseDeltaAxis.X).IsReleased(_input).Should().BeFalse();
        }
    }
}