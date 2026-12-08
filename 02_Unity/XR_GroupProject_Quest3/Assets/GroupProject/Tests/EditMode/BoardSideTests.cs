using NUnit.Framework;

namespace XRE.GroupProject.Tests
{
    // Tests the Calibrate result's board side, the Kinect check against base stations and paper edge
    public class BoardSideTests
    {
        const string Turned = "{\"ok\": true, \"message\": \"Placed.\", \"board_side\": {\"edge\": \"2-3\", \"turned\": true, "
            + "\"by\": \"the cameras and the base stations\", \"cameras\": {\"Kinect colour\": \"2-3\"}, \"kinect_bases_m\": {\"base1\": 4.068, \"base2\": 4.112}, "
            + "\"reference_m\": {\"base1\": 4.07, \"base2\": 4.11}, \"reference_at\": \"2026-12-01 00:59:43\", "
            + "\"text\": \"The board lay the other way round (the wands along corners 2 and 3), as the cameras and the base stations tell, so it was taken that way round.\"}}";

        [Test]
        public void ATurnedBoardIsTakenThatWayRoundAndJudgedByTheStations()
        {
            var s = WandsCalibration.BoardSide.From(Turned);
            Assert.IsTrue(s.Known && s.Turned);
            Assert.AreEqual("2-3", s.Edge);
            Assert.AreEqual(4.068f, s.Bases["base1"], 1e-4f);
            var (line, tone) = WandsCalibration.SideSentence(s);
            Assert.AreEqual("The board lay the other way round, so it was taken that way round. The Kinect is 4.07 and 4.11 m from the base stations, as at 00:59.", line);
            Assert.AreEqual(UiTone.Safe, tone);
        }

        [Test]
        public void TheKinectFarFromWhereTheStationsHadItIsACaution()
        {
            var s = WandsCalibration.BoardSide.From("{\"board\": {\"side\": {\"edge\": \"1-4\", \"turned\": false, \"by\": \"the cameras\", "
                + "\"kinect_bases_m\": {\"base1\": 0.85, \"base2\": 1.16}, \"reference_m\": {\"base1\": 4.07, \"base2\": 4.11}, \"reference_at\": \"2026-12-01 00:59:43\"}}}");
            var (line, tone) = WandsCalibration.SideSentence(s);
            Assert.AreEqual(UiTone.Caution, tone);
            Assert.AreEqual("The Kinect is 0.85 and 1.16 m from the base stations, against 4.07 and 4.11 m at 00:59: if neither moved, press both wands against the board's edge and calibrate again.", line);
            StringAssert.DoesNotContain("last calibration had it", line, "never judged against where the last calibration put it");
        }

        [Test]
        public void UncheckedOrMissing()
        {
            var unchecked_ = WandsCalibration.BoardSide.From("{\"board_side\": {\"by\": \"\", \"text\": \"Which way the board lay couldn't be checked: the cameras did not see the wands.\"}}");
            var (line, tone) = WandsCalibration.SideSentence(unchecked_);
            Assert.AreEqual(UiTone.Caution, tone);
            StringAssert.StartsWith("Which way the board lay couldn", line);
            Assert.IsNull(WandsCalibration.BoardSide.From("{\"ok\": true}"), "an answer without the check");
            Assert.AreEqual(("", UiTone.Safe), WandsCalibration.SideSentence(null));
            var first = WandsCalibration.BoardSide.From("{\"board_side\": {\"by\": \"the cameras\", \"kinect_bases_m\": {\"base1\": 4.068, \"base2\": 4.112}, \"reference_m\": {}}}");
            Assert.AreEqual(("The Kinect is 4.07 and 4.11 m from the base stations.", UiTone.Safe), WandsCalibration.SideSentence(first));
        }

        [Test]
        public void TheWandsTouchThePapersEdge()
        {
            float page = 609.6f * 109.7f / 110f, squares = 5f * 109.7f;
            Assert.AreEqual((page - squares) / 2f / 1000f, WandBoardFit.PaperMargin, 0.0002f);
        }
    }
}
