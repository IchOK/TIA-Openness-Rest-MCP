using System;
using System.IO;
using System.IO.Pipes;
using System.Threading;
using System.Windows.Forms;

namespace WinCC.GraphicsDesigner.Addins.Host
{
    internal static class SingleInstance
    {
        private const string MutexName = @"Local\WinCC.GraphicsDesigner.Addins";
        private const string PipeName = "WinCC.GraphicsDesigner.Addins";

        private static Mutex _mutex;
        private static Thread _thread;
        private static volatile bool _stop;
        private static MainForm _form;

        public static bool Acquire(string addinId)
        {
            bool createdNew;
            _mutex = new Mutex(true, MutexName, out createdNew);
            if (createdNew)
                return true;

            bool owned = false;
            try
            {
                owned = _mutex.WaitOne(0);
            }
            catch (AbandonedMutexException)
            {
                owned = true;
            }

            if (owned)
                return true;

            Signal(addinId);
            return false;
        }

        public static void Attach(MainForm form)
        {
            _form = form;
            _stop = false;
            _thread = new Thread(Listen);
            _thread.IsBackground = true;
            _thread.Name = "AddinInstancePipe";
            _thread.Start();
        }

        public static void Shutdown()
        {
            _stop = true;
            try
            {
                using (NamedPipeClientStream client = new NamedPipeClientStream(".", PipeName, PipeDirection.Out))
                {
                    client.Connect(300);
                    using (StreamWriter writer = new StreamWriter(client))
                        writer.WriteLine(string.Empty);
                }
            }
            catch (Exception)
            {
            }
        }

        private static void Signal(string addinId)
        {
            try
            {
                using (NamedPipeClientStream client = new NamedPipeClientStream(".", PipeName, PipeDirection.Out))
                {
                    client.Connect(2000);
                    using (StreamWriter writer = new StreamWriter(client))
                        writer.WriteLine(addinId ?? string.Empty);
                }
            }
            catch (Exception)
            {
                MessageBox.Show(
                    "Die Add-in-Sammlung läuft bereits, konnte aber nicht in den Vordergrund geholt werden.",
                    "WinCC Graphics Designer Add-ins",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
            }
        }

        private static void Listen()
        {
            while (!_stop)
            {
                try
                {
                    using (NamedPipeServerStream server = new NamedPipeServerStream(PipeName, PipeDirection.In))
                    {
                        server.WaitForConnection();
                        if (_stop)
                            break;

                        using (StreamReader reader = new StreamReader(server))
                        {
                            string line = reader.ReadLine();
                            MainForm form = _form;
                            if (form != null && !form.IsDisposed)
                            {
                                form.BeginInvoke(
                                    new Action<string>(form.RequestOpenAddin),
                                    line ?? string.Empty);
                            }
                        }
                    }
                }
                catch (Exception)
                {
                    if (_stop)
                        break;
                    Thread.Sleep(200);
                }
            }
        }
    }
}
