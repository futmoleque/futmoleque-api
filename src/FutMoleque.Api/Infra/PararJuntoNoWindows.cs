using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace FutMoleque.Api.Infra;

/// <summary>
/// No Windows, prende um processo filho (e os filhos dele) a um Job Object com KILL_ON_JOB_CLOSE:
/// se a API morrer de repente (parar o debug, taskkill /f, fechar a janela), o Windows fecha o job e mata o filho junto.
/// </summary>
internal static class PararJuntoNoWindows
{
    private const int InformacaoEstendidaDeLimites = 9;
    private const uint MatarAoFecharOJob = 0x2000;

    /// <summary>Devolve o job; mantenha a referência viva enquanto a API roda (fechá-lo mata o filho).</summary>
    public static SafeFileHandle? Prender(Process filho)
    {
        if (!OperatingSystem.IsWindows()) return null;

        var job = CreateJobObject(IntPtr.Zero, null);
        if (job.IsInvalid) throw new Win32Exception();

        var limites = new LimitesEstendidos { Basicos = new LimitesBasicos { Flags = MatarAoFecharOJob } };
        if (!SetInformationJobObject(job, InformacaoEstendidaDeLimites, ref limites, (uint)Marshal.SizeOf<LimitesEstendidos>())
            || !AssignProcessToJobObject(job, filho.SafeHandle))
        {
            var erro = new Win32Exception();
            job.Dispose();
            throw erro;
        }

        return job;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct LimitesBasicos
    {
        public long TempoPorProcesso, TempoPorJob;
        public uint Flags;
        public nuint MemoriaMinima, MemoriaMaxima;
        public uint LimiteDeProcessos;
        public nuint Afinidade;
        public uint ClasseDePrioridade, ClasseDeEscalonamento;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct LimitesEstendidos
    {
        public LimitesBasicos Basicos;
        public ulong Leituras, Escritas, Outras, BytesLidos, BytesEscritos, OutrosBytes;
        public nuint MemoriaPorProcesso, MemoriaDoJob, PicoPorProcesso, PicoDoJob;
    }

    [DllImport("kernel32.dll", EntryPoint = "CreateJobObjectW", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern SafeFileHandle CreateJobObject(IntPtr atributos, string? nome);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetInformationJobObject(SafeFileHandle job, int classe, ref LimitesEstendidos info, uint tamanho);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool AssignProcessToJobObject(SafeFileHandle job, SafeProcessHandle processo);
}
