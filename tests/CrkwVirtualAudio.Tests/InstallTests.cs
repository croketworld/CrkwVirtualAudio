using CrkwVirtualAudio.Audio;
using CrkwVirtualAudio.Installation;

namespace CrkwVirtualAudio.Tests;

public sealed class InstallTests
{
    private readonly FakeSystem _system = new();
    private readonly FakeAudio _audio = new();
    private readonly FakeJournal _journal = new();
    private int _journalsOpened;

    public static TheoryData<string, bool> Failures => new(
        from step in new[] { "AddPackage", "CreateDevice", "BindDriver" }
        from after in new[] { false, true }
        select (step, after));

    [Fact]
    public void Instala_en_orden_y_lo_anota()
    {
        OperationResult result = Install();

        Assert.Equal(Outcome.Done, result.Outcome);
        Assert.Equal(["AddPackage", "CreateDevice", "BindDriver"], _system.Changes);
        Assert.All(result.Steps, step => Assert.Equal(StepStatus.Done, step.Status));
        Assert.Equal("oem42.inf", result.Steps[0].Detail);
        Assert.Empty(result.Warnings);
        Assert.True(_journal.Entries[^1].Finished);
        Assert.Equal("real", Assert.Single(_journal.Entries[0].DefaultsBefore).Id);
    }

    [Fact]
    public void Anota_cada_paso_antes_de_hacerlo()
    {
        _ = Install();

        Assert.Equal(StepStatus.Started, _journal.Entries[0].Steps[0].Status);
        Assert.Equal(StepStatus.Done, _journal.Entries[1].Steps[0].Status);
        Assert.Equal(StepStatus.Started, _journal.Entries[2].Steps[1].Status);
    }

    [Theory]
    [MemberData(nameof(Failures))]
    public void Si_falla_un_paso_deshace_todo(string step, bool afterDoing)
    {
        (_system.FailAt, _system.FailAfterDoing) = (step, afterDoing);

        OperationResult result = Install();

        Assert.Equal(Outcome.RolledBack, result.Outcome);
        Assert.True(_system.ReadInstalled().IsEmpty);
        Assert.Empty(result.Remains);
        Assert.Contains(step, result.Error, StringComparison.Ordinal);
        Assert.All(result.Steps, record => Assert.Equal(StepStatus.Undone, record.Status));
        Assert.True(_journal.Entries[^1].Finished);
    }

    [Fact]
    public void Deshace_en_orden_inverso()
    {
        (_system.FailAt, _system.FailAfterDoing) = ("BindDriver", true);

        _ = Install();

        Assert.Equal(["AddPackage", "CreateDevice", "BindDriver", "RemoveDevice", "RemovePackage", "RemoveService"], _system.Changes);
    }

    [Fact]
    public void Si_el_dispositivo_no_arranca_deshace_todo()
    {
        _system.ProblemCode = 52;

        OperationResult result = Install();

        Assert.Equal(Outcome.RolledBack, result.Outcome);
        Assert.Contains("52", result.Error, StringComparison.Ordinal);
        Assert.True(_system.ReadInstalled().IsEmpty);
    }

    [Fact]
    public void Si_falla_el_registro_nunca_queda_a_medias()
    {
        for (int write = 1; write <= 9; write++)
        {
            FakeSystem system = new();
            FakeJournal journal = new() { FailAtWrite = write };

            OperationResult result = new DriverInstaller(system, _audio, () => journal, TimeSpan.Zero).Install(new("paquete"));

            InstalledState left = system.ReadInstalled();
            Assert.True(result.Outcome == Outcome.Done ? left.IsWorking : left.IsEmpty, $"escritura {write}: {result.Outcome}");
        }
    }

    [Fact]
    public void Si_no_puede_deshacer_lo_dice_y_desinstalar_lo_arregla()
    {
        _system.FailAt = "BindDriver";
        _ = _system.AlwaysFail.Add("RemovePackage");

        OperationResult result = Install();

        Assert.Equal(Outcome.Incomplete, result.Outcome);
        Assert.Contains("oem42.inf", Assert.Single(result.Remains), StringComparison.Ordinal);
        Assert.False(_journal.Entries[^1].Finished);

        _system.AlwaysFail.Clear();
        Assert.Equal(Outcome.Done, Installer().Uninstall().Outcome);
        Assert.Equal(Outcome.NothingToDo, Installer().Uninstall().Outcome);
    }

    [Fact]
    public void Si_hay_que_reiniciar_lo_dice()
    {
        (_system.NeedsRestart, _system.ProblemCode) = (true, 14);

        Assert.Equal(Outcome.RestartRequired, Install().Outcome);
    }

    [Fact]
    public void Simular_no_cambia_nada_ni_abre_el_registro()
    {
        OperationResult result = Installer().Install(new("paquete", Simulate: true));

        Assert.Equal(Outcome.Done, result.Outcome);
        Assert.Equal(4, result.Steps.Count);
        Assert.All(result.Steps, step => Assert.Equal(StepStatus.Planned, step.Status));
        AssertUntouched();
    }

    [Theory]
    [InlineData("windows")]
    [InlineData("package")]
    [InlineData("signature")]
    [InlineData("computer")]
    [InlineData("installed")]
    [InlineData("restart")]
    public void Si_no_se_cumple_algo_no_cambia_nada(string check)
    {
        Break(check);

        OperationResult result = Install();

        Assert.Equal(Outcome.Refused, result.Outcome);
        Assert.Equal(check, Assert.Single(result.Checks, item => !item.Passed).Id);
        AssertUntouched();
    }

    [Fact]
    public void Sin_permisos_pide_elevacion_y_no_cambia_nada()
    {
        _system.State = _system.State with { IsAdministrator = false };

        Assert.Equal(Outcome.NeedsAdministrator, Install().Outcome);
        AssertUntouched();
    }

    [Fact]
    public void En_un_equipo_real_el_controlador_de_prueba_hay_que_aceptarlo()
    {
        _system.State = _system.State with { IsVirtualMachine = false };
        Assert.Equal(Outcome.Refused, Install().Outcome);
        AssertUntouched();

        Assert.Equal(Outcome.Done, Installer().Install(new("paquete", AllowTestDriver: true)).Outcome);
    }

    [Fact]
    public void Si_falta_el_controlador_solo_se_dice_eso()
    {
        _system.Package = _system.Package with { Signature = PackageSignature.None, Problem = "falta" };
        Assert.Equal("falta", Assert.Single(Installer().Check(new("paquete")), check => !check.Passed).Message);
    }

    [Theory]
    [InlineData(PackageSignature.None, true, true, false)]
    [InlineData(PackageSignature.Test, false, true, false)]
    [InlineData(PackageSignature.Test, true, false, false)]
    [InlineData(PackageSignature.Test, true, true, true)]
    [InlineData(PackageSignature.Microsoft, false, false, true)]
    public void La_firma_decide(PackageSignature signature, bool testMode, bool trusted, bool accepted)
    {
        _system.State = _system.State with { TestMode = testMode };
        _system.Package = _system.Package with { Signature = signature, CertificateTrusted = trusted };

        Assert.Equal(accepted, Installer().Check(new("paquete")).Single(check => check.Id == "signature").Passed);
    }

    [Fact]
    public void Avisa_si_Windows_cambia_el_predeterminado()
    {
        _audio.SwitchesDefault = true;

        OperationResult result = Install();

        Assert.Equal(Outcome.Done, result.Outcome);
        Assert.Contains(FakeAudio.Speaker.Name, Assert.Single(result.Warnings), StringComparison.Ordinal);
    }

    [Fact]
    public void Avisa_si_no_aparecen_los_extremos()
    {
        _ = _audio.Endpoints.Remove(FakeAudio.OurMicrophone);

        Assert.Single(Install().Warnings);
    }

    [Fact]
    public void Desinstalar_quita_todo_y_se_puede_repetir()
    {
        _ = Install();

        Assert.Equal(Outcome.Done, Installer().Uninstall().Outcome);
        Assert.True(_system.ReadInstalled().IsEmpty);
        Assert.Equal(Outcome.NothingToDo, Installer().Uninstall().Outcome);
    }

    [Theory]
    [InlineData("RemoveDevice")]
    [InlineData("RemovePackage")]
    [InlineData("RemoveService")]
    public void Desinstalar_sigue_aunque_falle_un_paso(string step)
    {
        _ = Install();
        _ = _system.AlwaysFail.Add(step);

        OperationResult result = Installer().Uninstall();

        Assert.Equal(Outcome.Incomplete, result.Outcome);
        Assert.Single(result.Remains);
        Assert.Equal(3, result.Steps.Count);
    }

    [Fact]
    public void Desinstalar_sin_permisos_o_simulando_no_cambia_nada()
    {
        _ = Install();
        _system.Changes.Clear();

        Assert.Equal(Outcome.Done, Installer().Uninstall(simulate: true).Outcome);
        _system.State = _system.State with { IsAdministrator = false };
        Assert.Equal(Outcome.NeedsAdministrator, Installer().Uninstall().Outcome);
        Assert.Empty(_system.Changes);
    }

    [Fact]
    public async Task Dos_instalaciones_a_la_vez_no_se_mezclan()
    {
        using Mutex other = new(false, @"Global\CrkwVirtualAudio.Installation");
        Assert.True(other.WaitOne(0));
        VirtualAudio virtualAudio = new(_system, _audio, () => _journal, TimeSpan.Zero, () => null);

        OperationResult result = await Task.Factory.StartNew(() => virtualAudio.Install(new("paquete")), TestContext.Current.CancellationToken, TaskCreationOptions.LongRunning, TaskScheduler.Default);

        Assert.Equal(Outcome.Refused, result.Outcome);
        AssertUntouched();
    }

    [Fact]
    public void Sin_servicio_de_sonido_se_instala_y_se_desinstala_igual()
    {
        _audio.Broken = true;
        OperationResult installed = Install();
        Assert.Equal(Outcome.Done, installed.Outcome);
        Assert.Contains("sin servicio", Assert.Single(installed.Warnings), StringComparison.Ordinal);

        Assert.Equal(Outcome.Done, Installer().Uninstall().Outcome);
        Assert.True(_system.ReadInstalled().IsEmpty);
    }

    [Fact]
    public void El_registro_guarda_el_primer_error()
    {
        _system.FailAt = "CreateDevice";
        _ = _system.AlwaysFail.Add("RemovePackage");
        _ = Install();
        Assert.Contains("CreateDevice", _journal.Entries[^1].Error, StringComparison.Ordinal);
    }

    [Fact]
    public void El_estado_avisa_de_lo_que_se_quedo_a_medias()
    {
        VirtualAudio virtualAudio = new(_system, _audio, () => _journal, TimeSpan.Zero, () => _journal.Entries.LastOrDefault());
        Assert.Null(virtualAudio.ReadStatus().Unfinished);

        _system.FailAt = "BindDriver";
        _ = _system.AlwaysFail.Add("RemoveDevice");
        Assert.Equal(Outcome.Incomplete, virtualAudio.Install(new("paquete")).Outcome);
        Assert.Equal("install", virtualAudio.ReadStatus().Unfinished?.Operation);

        _system.AlwaysFail.Clear();
        Assert.Equal(Outcome.Done, virtualAudio.Uninstall().Outcome);
        Assert.Null(virtualAudio.ReadStatus().Unfinished);
    }

    [Fact]
    public void El_estado_se_puede_leer_sin_servicio_de_sonido()
    {
        _audio.Broken = true;
        Status status = new VirtualAudio(_system, _audio, () => _journal, TimeSpan.Zero, () => null).ReadStatus();
        Assert.Empty(status.Endpoints);
        Assert.Contains("sin servicio", status.AudioProblem, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(null, EndpointKind.Output, "ours-out")]
    [InlineData(null, EndpointKind.Input, "ours-in")]
    [InlineData("real", EndpointKind.Output, "real")]
    [InlineData("altavoces (REALTEK)", null, "real")]
    [InlineData("realtek", null, "real")]
    [InlineData("realtek", EndpointKind.Input, null)]
    [InlineData("CrkwVirtualAudio", EndpointKind.Output, "ours-out")]
    [InlineData("CrkwVirtualAudio", EndpointKind.Input, "ours-in")]
    [InlineData("CrkwVirtualAudio", null, null)]
    [InlineData("no existe", null, null)]
    public void Busca_un_dispositivo_por_su_nombre_o_identificador(string? name, EndpointKind? kind, string? expected) =>
        Assert.Equal(expected, new VirtualAudio(_system, _audio, () => _journal, TimeSpan.Zero, () => null).FindEndpoint(name, kind)?.Id);

    private DriverInstaller Installer() => new(_system, _audio, OpenJournal, TimeSpan.Zero);

    private OperationResult Install() => Installer().Install(new("paquete"));

    private FakeJournal OpenJournal()
    {
        _journalsOpened++;
        return _journal;
    }

    private void AssertUntouched()
    {
        Assert.Empty(_system.Changes);
        Assert.Equal(0, _journalsOpened);
    }

    private void Break(string check)
    {
        switch (check)
        {
            case "windows": _system.State = _system.State with { Build = 19045 }; break;
            case "package": _system.Package = _system.Package with { Problem = "falta el binario" }; break;
            case "signature": _system.State = _system.State with { TestMode = false }; break;
            case "computer": _system.State = _system.State with { IsVirtualMachine = false }; break;
            case "installed": _system.Packages.Add("oem7.inf"); break;
            default: _system.State = _system.State with { RestartPending = true }; break;
        }
    }
}
