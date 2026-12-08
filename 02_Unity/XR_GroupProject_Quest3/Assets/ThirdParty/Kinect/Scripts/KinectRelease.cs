namespace Windows.Kinect
{
    // Release() lets go of a wrapper's Kinect object now, on the calling thread, as its finalizer otherwise would on the
    // finalizer thread, possibly while the application shuts down.
    public sealed partial class KinectSensor
    {
        public void Release()
        {
            Dispose(true);
            System.GC.SuppressFinalize(this);
        }
    }

    public sealed partial class BodyFrameSource
    {
        public void Release()
        {
            Dispose(true);
            System.GC.SuppressFinalize(this);
        }
    }

    public sealed partial class Body
    {
        public void Release()
        {
            Dispose(true);
            System.GC.SuppressFinalize(this);
        }
    }
}
