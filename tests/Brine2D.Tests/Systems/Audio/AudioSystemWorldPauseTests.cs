using Brine2D.Audio;
using Brine2D.Core;
using Brine2D.ECS;
using Brine2D.Systems.Audio;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Brine2D.Tests.Systems.Audio;

public class AudioSystemWorldPauseTests : TestBase
{
    private static readonly GameTime Frame = new(TimeSpan.Zero, TimeSpan.FromSeconds(0.016));

    private readonly IAudioPlayer _audio = Substitute.For<IAudioPlayer>();

    private AudioSystem CreateSystem(bool pauseSounds)
    {
        _audio.IsTrackAlive(Arg.Any<nint>()).Returns(true);
        return new AudioSystem(_audio, NullLogger<AudioSystem>.Instance) { PauseSoundsWhenWorldPaused = pauseSounds };
    }

    private (Entity Entity, SoundEffectSourceComponent Source) AddPlayingSource(IEntityWorld world, nint track)
    {
        var sound = Substitute.For<ISoundEffect>();
        sound.Name.Returns("blip");
        sound.IsLoaded.Returns(true);
        _audio.PlaySound(sound, Arg.Any<float>(), Arg.Any<int>(), Arg.Any<float>(), Arg.Any<float>(), Arg.Any<int>(), Arg.Any<string?>())
            .Returns(track);

        var entity = world.CreateEntity().AddComponent<SoundEffectSourceComponent>(s =>
        {
            s.SoundEffect = sound;
            s.TriggerPlay = true;
        });
        world.Flush();
        return (entity, entity.GetComponent<SoundEffectSourceComponent>()!);
    }

    [Fact]
    public void Update_WorldPausedAndOptionOn_PausesSoundsOnce()
    {
        var world = CreateTestWorld();
        using var system = CreateSystem(pauseSounds: true);
        world.IsPaused = true;

        system.Update(world, Frame);
        system.Update(world, Frame);

        _audio.Received(1).SuspendSounds();
    }

    [Fact]
    public void Update_WorldPausedAndOptionOff_DoesNotPauseSounds()
    {
        var world = CreateTestWorld();
        using var system = CreateSystem(pauseSounds: false);
        world.IsPaused = true;

        system.Update(world, Frame);

        _audio.DidNotReceive().SuspendSounds();
    }

    [Fact]
    public void Update_WorldNotPaused_DoesNothing()
    {
        var world = CreateTestWorld();
        using var system = CreateSystem(pauseSounds: true);

        system.Update(world, Frame);

        _audio.DidNotReceive().SuspendSounds();
        _audio.DidNotReceive().ResumeSuspendedSounds();
    }

    [Fact]
    public void Update_WorldUnpaused_ResumesSoundsOnce()
    {
        var world = CreateTestWorld();
        using var system = CreateSystem(pauseSounds: true);
        world.IsPaused = true;
        system.Update(world, Frame);

        world.IsPaused = false;
        system.Update(world, Frame);
        system.Update(world, Frame);

        _audio.Received(1).ResumeSuspendedSounds();
    }

    [Fact]
    public void Update_OptionTurnedOffWhilePaused_ResumesSounds()
    {
        var world = CreateTestWorld();
        using var system = CreateSystem(pauseSounds: true);
        world.IsPaused = true;
        system.Update(world, Frame);

        system.PauseSoundsWhenWorldPaused = false;
        system.Update(world, Frame);

        _audio.Received(1).ResumeSuspendedSounds();
    }

    [Fact]
    public void Update_PausedWorld_NeverPausesMusic()
    {
        var world = CreateTestWorld();
        using var system = CreateSystem(pauseSounds: true);
        world.IsPaused = true;

        system.Update(world, Frame);

        _audio.DidNotReceive().PauseMusic();
    }

    [Fact]
    public void Update_PauseAndUnpause_LeavesIndividualTrackPausingToTheAudioService()
    {
        var world = CreateTestWorld();
        using var system = CreateSystem(pauseSounds: true);
        var (_, source) = AddPlayingSource(world, track: 7);
        system.Update(world, Frame);
        source.TriggerPause = true;
        system.Update(world, Frame);
        _audio.ClearReceivedCalls();

        world.IsPaused = true;
        system.Update(world, Frame);
        world.IsPaused = false;
        system.Update(world, Frame);

        Received.InOrder(() =>
        {
            _audio.SuspendSounds();
            _audio.ResumeSuspendedSounds();
        });
        _audio.DidNotReceive().PauseTrack(Arg.Any<nint>());
        _audio.DidNotReceive().ResumeTrack(Arg.Any<nint>());
        _audio.DidNotReceive().PauseAllSounds();
        _audio.DidNotReceive().ResumeAllSounds();
    }
    [Fact]
    public void Dispose_WhileSoundsPausedByWorld_ResumesSounds()
    {
        var world = CreateTestWorld();
        var system = CreateSystem(pauseSounds: true);
        world.IsPaused = true;
        system.Update(world, Frame);

        system.Dispose();

        _audio.Received(1).ResumeSuspendedSounds();
    }

    [Fact]
    public void Dispose_WhenSoundsNotPausedByWorld_DoesNotResumeSounds()
    {
        var world = CreateTestWorld();
        var system = CreateSystem(pauseSounds: true);
        system.Update(world, Frame);

        system.Dispose();

        _audio.DidNotReceive().ResumeSuspendedSounds();
    }
}
