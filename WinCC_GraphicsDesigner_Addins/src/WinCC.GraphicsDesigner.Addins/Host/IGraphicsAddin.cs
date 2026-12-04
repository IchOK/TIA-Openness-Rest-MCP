namespace WinCC.GraphicsDesigner.Addins.Host
{
    internal interface IGraphicsAddin
    {
        string Id { get; }

        string Title { get; }

        string Description { get; }

        void Run(System.Windows.Forms.IWin32Window owner, GraphicsSession session);
    }
}
