namespace AndroidSideloader
{
    public class ProcessOutput
    {
        public string Output;
        public string Error;
        public int? ExitCode { get; }

        public ProcessOutput(string output = "", string error = "", int? exitCode = null)
        {
            Output = output;
            Error = error;
            ExitCode = exitCode;
        }

        public static ProcessOutput operator +(ProcessOutput a, ProcessOutput b)
        {
            return new ProcessOutput(a.Output + b.Output, a.Error + b.Error);
        }
    }
}
