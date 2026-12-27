// Tests for SynthesisPipeline.h: cutting text, sizing pieces, and ordering
// audio with events, and for a rate and a pitch. No engine and no SAPI: built and run on its own by
// scripts\test-synthesis-pipeline.ps1.
//
// Each check prints one line when it fails; the exit code is the number of
// failures.

#include "../SynthesisPipeline.h"

#include <cstdio>
#include <string>
#include <thread>

namespace
{
	int g_failures = 0;

	void Check(bool ok, const char* what, const std::string& detail = {})
	{
		if (ok)
			return;
		++g_failures;
		if (detail.empty())
			std::printf("FAIL  %s\n", what);
		else
			std::printf("FAIL  %s  [%s]\n", what, detail.c_str());
	}

	std::string Quoted(std::wstring_view text, size_t start, size_t end)
	{
		std::string out = "\"";
		for (const wchar_t c : text.substr(start, end - start))
			out += c < 128 ? static_cast<char>(c) : '?';
		return out + "\"";
	}

	// The ends of the pieces of `text`, as the adapter walks them: past the
	// space after a sentence, then to the end of the piece.
	std::vector<size_t> PieceEnds(std::wstring_view text)
	{
		std::vector<size_t> ends;
		for (size_t at = 0; at < text.size();)
		{
			while (at < text.size() && SynthesisPipeline::IsSpace(text[at]))
				++at;
			if (at >= text.size())
				break;
			const size_t end = SynthesisPipeline::FindPieceEnd(text, at);
			if (end <= at)
				break;
			ends.push_back(end);
			at = end;
		}
		return ends;
	}

	void TestSentenceEnds()
	{
		using SynthesisPipeline::IsSentenceEnd;
		const std::wstring_view decimals = L"It costs 1.5 coins.";
		Check(!IsSentenceEnd(decimals, 10), "a dot between digits is a decimal point", "1.");
		Check(IsSentenceEnd(decimals, decimals.size()), "a full stop at the end ends the sentence");
		const std::wstring_view quoted = L"He said \"Go now.\" And left.";   // the closing quote is at 16
		Check(!IsSentenceEnd(quoted, 16), "no sentence end before the closing quote", "now.\"");
		Check(IsSentenceEnd(quoted, 17), "the sentence ends after its closing quote");
		const std::wstring_view mr = L"Mr. Smith arrived late. The train was gone.";   // the second full stop is at 22
		Check(!IsSentenceEnd(mr, 3), "an abbreviation does not end a sentence", "Mr.");
		Check(IsSentenceEnd(mr, 23), "the sentence ends at its full stop");
		const std::wstring_view initials = L"J. K. Rowling wrote it. Another one.";
		Check(!IsSentenceEnd(initials, 2) && !IsSentenceEnd(initials, 5), "initials do not end sentences", "J. K.");
		const std::wstring_view url = L"See example.com for more. Then go.";
		Check(!IsSentenceEnd(url, 15), "a dot inside a word is not a sentence end", "example.com");
		const std::wstring_view cjk = L"\u4F60\u597D\u3002\u4F60\u597D\u5417\uFF1F";   // 你好。你好吗？
		Check(IsSentenceEnd(cjk, 3) && IsSentenceEnd(cjk, cjk.size()), "CJK full stops end sentences without a space after them");
		const std::wstring_view line = L"First line\nsecond: third";
		Check(IsSentenceEnd(line, 11) && IsSentenceEnd(line, 18), "a line break and a colon end a sentence");
		Check(!IsSentenceEnd(line, 0) && !IsSentenceEnd(line, line.size() + 1), "no sentence ends before the text or after it");
	}

	void TestPieces()
	{
		using SynthesisPipeline::FindPieceEnd;
		const std::wstring shortText = L"Hi.";
		Check(FindPieceEnd(shortText, 0) == 3, "a text that fits a piece is one piece");

		const std::wstring two = L"Hi. Two words here! More.";
		Check(FindPieceEnd(two, 0) == two.size(), "very short sentences go together", Quoted(two, 0, two.size()));

		std::wstring shortSentences;
		for (int i = 0; i < 30; ++i)
			shortSentences += L"Yes. No. Maybe. ";
		// "Yes. No. Maybe. " five times (75 characters), then "Yes. No. ": short
		// sentences go together until the piece has kMinPieceChars to it.
		Check(FindPieceEnd(shortSentences, 0) == 84, "short sentences go together until the piece has something to it", std::to_string(FindPieceEnd(shortSentences, 0)));

		const std::wstring longSentence = L"aaaa bbbb cccc dddd eeee.";
		Check(FindPieceEnd(longSentence, 0) == longSentence.size(), "a sentence is a piece");

		// A sentence longer than a full piece is cut, after a word, and each
		// further piece starts where the last ended until the rest of the
		// sentence fits one.
		std::wstring veryLong;
		while (veryLong.size() < 1000)
			veryLong += L"word ";
		veryLong.back() = L'.';
		Check(FindPieceEnd(veryLong, 0) == 400 && veryLong[399] == L' ', "a sentence longer than a full piece is cut after a word", std::to_string(FindPieceEnd(veryLong, 0)));
		Check(FindPieceEnd(veryLong, 400) == 800, "and the next piece starts where the last ended", std::to_string(FindPieceEnd(veryLong, 400)));

		const std::wstring noSpace = L"\u4F60\u597D\u4F60\u597D\u4F60\u597D\u4F60\u597D\u4F60\u597D";   // no spaces, no stops
		Check(FindPieceEnd(noSpace, 0) == noSpace.size(), "text with neither spaces nor stops is one piece while it fits one");

		// Every character spoken exactly once, in order, and no sentence cut.
		std::wstring longText;
		for (int i = 0; i < 60; ++i)
			longText += L"The garden had gone quiet by the time the last visitors left, and the only sound was water moving through the old stone channel. ";
		const std::vector<size_t> ends = PieceEnds(longText);
		const size_t spokenEnd = longText.find_last_not_of(L" \t\r\n") + 1;   // the text ends with a space
		Check(!ends.empty() && ends.back() == spokenEnd, "the pieces cover the text", std::to_string(ends.empty() ? 0 : ends.back()));
		size_t at = 0, biggest = 0;
		bool inOrder = true, onSentences = true;
		for (const size_t end : ends)
		{
			inOrder = inOrder && end > at;
			onSentences = onSentences && (end == longText.size() || SynthesisPipeline::IsSentenceEnd(longText, end));
			biggest = (std::max)(biggest, end - at);
			at = end;
		}
		Check(inOrder, "the pieces are in order without overlap");
		Check(onSentences, "every piece ends at a sentence end");
		Check(biggest <= SynthesisPipeline::kMaxPieceChars, "no piece is longer than a full piece", std::to_string(biggest));
		Check(ends.size() == 60, "a sentence that is something by itself is a piece by itself", std::to_string(ends.size()));
	}


	void TestFirstPiece()
	{
		using SynthesisPipeline::FindFirstPieceEnd;
		using SynthesisPipeline::FindPieceEnd;
		using SynthesisPipeline::IsClauseEnd;

		const std::wstring sentence = L"This is the first sentence a voice speaks, and it is about fifteen words long.";
		const size_t comma = sentence.find(L',');
		Check(FindFirstPieceEnd(sentence, 0) == comma + 1, "a long first sentence is cut after its first clause", Quoted(sentence, 0, FindFirstPieceEnd(sentence, 0)));
		Check(FindPieceEnd(sentence, 0) == sentence.size(), "and is one piece without the rule, as before");

		const std::wstring late = L"When we got home, after a long day out, we made some tea, and talked until the light went.";
		const size_t second = late.find(L',', late.find(L',') + 1);
		Check(FindFirstPieceEnd(late, 0) == second + 1, "a clause with too little to it is passed over for the next", Quoted(late, 0, FindFirstPieceEnd(late, 0)));

		const std::wstring none = L"The quick brown fox jumps over the lazy dog again and again.";
		Check(FindFirstPieceEnd(none, 0) == none.size(), "a first sentence with no clause end is one piece");

		const std::wstring shortText = L"I would like a drink.";
		Check(FindFirstPieceEnd(shortText, 0) == shortText.size(), "a short first sentence is not cut");

		const std::wstring grouped = L"Yes. I think that would be fine, thanks, but not until tomorrow morning.";
		Check(FindPieceEnd(grouped, 0) == grouped.size() && FindFirstPieceEnd(grouped, 0) == grouped.find(L',') + 1,
			"a first sentence grouped with short ones is cut within the group", Quoted(grouped, 0, FindFirstPieceEnd(grouped, 0)));

		const std::wstring number = L"The total came to 1,000 dollars, which was more than planned.";
		const size_t inNumber = number.find(L','), afterDollars = number.find(L',', inNumber + 1);
		Check(!IsClauseEnd(number, inNumber + 1), "the comma of a number is not a clause end", Quoted(number, 0, inNumber + 1));
		Check(FindFirstPieceEnd(number, 0) == afterDollars + 1, "so the first piece ends at the clause after it", Quoted(number, 0, FindFirstPieceEnd(number, 0)));

		const std::wstring quoted = L"\u201CWell, I never expected that,\u201D she said, and sat down slowly.";
		Check(FindFirstPieceEnd(quoted, 0) == quoted.find(L'\u201D') + 1, "a closing quote after the comma belongs to the first piece", Quoted(quoted, 0, FindFirstPieceEnd(quoted, 0)));

		const std::wstring littleLeft = L"Well, I think that is quite enough now, thanks.";
		Check(FindFirstPieceEnd(littleLeft, 0) == littleLeft.size(), "nothing is cut off when too little would be left to follow");

		// A script written without spaces: its clause marks need no space after them, and a
		// clause there says more with fewer characters, so the first one is passed over.
		const std::wstring clause = L"\u6211\u4EEC\u4E00\u8D77\u53BB\u516C\u56ED\u6563\u6B65\u7136\u540E\u56DE\u5BB6\u5403\u996D";   // 15 characters
		std::wstring cjk;
		for (int i = 0; i < 4; ++i)
			cjk += clause + (i < 3 ? std::wstring(L"\uFF0C") : std::wstring(L"\u3002"));
		Check(IsClauseEnd(cjk, 16) && FindFirstPieceEnd(cjk, 0) == 32, "a clause mark of a script without spaces ends a clause, and the cut comes at the second", std::to_string(FindFirstPieceEnd(cjk, 0)));

		const std::wstring indented = L"  " + sentence;
		Check(FindFirstPieceEnd(indented, 2) == 2 + comma + 1, "the cut is counted from where the piece starts, as the adapter passes it");

		// Over a long text, as the adapter walks it: the first piece ends at a clause, and
		// the pieces after it are the pieces there always were, in order, to the end.
		std::wstring longText;
		for (int i = 0; i < 60; ++i)
			longText += L"The garden had gone quiet by the time the last visitors left, and the only sound was water moving through the old stone channel. ";
		const size_t first = FindFirstPieceEnd(longText, 0);
		Check(first == longText.find(L',') + 1, "the first piece of a long text ends after its first clause", Quoted(longText, 0, first));
		Check(first >= SynthesisPipeline::kFirstPieceMinChars && FindPieceEnd(longText, 0) - first >= SynthesisPipeline::kFirstPieceRestChars,
			"and both it and what follows have something to them", std::to_string(first) + " of " + std::to_string(FindPieceEnd(longText, 0)));
		bool inOrder = true, onSentences = true, shorter = true;
		size_t at = first, last = 0;
		while (at < longText.size())
		{
			while (at < longText.size() && SynthesisPipeline::IsSpace(longText[at]))
				++at;
			if (at >= longText.size())
				break;
			const size_t end = FindPieceEnd(longText, at);
			inOrder = inOrder && end > at && at >= last;
			onSentences = onSentences && SynthesisPipeline::IsSentenceEnd(longText, end);
			at = end;
			last = end;
		}
		Check(inOrder, "the pieces after the first are in order without overlap");
		Check(onSentences, "and every one of them ends at a sentence end");
		for (const wchar_t* text : { sentence.c_str(), late.c_str(), none.c_str(), shortText.c_str(), grouped.c_str(), quoted.c_str(), littleLeft.c_str() })
			shorter = shorter && FindFirstPieceEnd(text, 0) <= FindPieceEnd(text, 0);
		Check(shorter, "the first piece is never longer than the piece it comes from");
	}

	void TestHandedInOneGo()
	{
		using SynthesisPipeline::HandedInOneGo;
		const double second = 48000.0;   // bytes of one second of 24 kHz 16-bit audio
		const double five = 5.0 * second;
		// As measured through the runtime's 1.21.8: a sentence of fifteen words, and
		// the moment its first and its last chunk arrived, in milliseconds.
		struct Measured { const char* voice; double first, last; bool atOnce; };
		const Measured measured[] = {
			{"Phonon 31m, in one burst", 2247, 2248, true},
			{"Phonon 31m, again", 2984, 2984, true},
			{"Piper Amy low", 420, 420, true},
			{"Piper Amy low, again", 536, 536, true},
			{"MMS English, its chunks in a run at the end of a long making", 5328, 5429, true},
			{"MMS English, again", 4445, 4561, true},
			{"MMS English, a slower run", 7158, 7624, true},
			{"Coqui Ljspeech", 4803, 4803, true},
			{"Kokoro v0_19, handed over as it was made", 3571, 6093, false},
			{"Kokoro v0_19, again", 3845, 7374, false},
			{"Kokoro v0_19, on a busier machine", 6342, 11653, false},
			{"Pocket tts, handed over as it was made", 2625, 3574, false},
			{"Pocket tts, again", 2441, 3280, false},
		};
		for (const Measured& m : measured)
			Check(HandedInOneGo(m.first, m.last, five, second) == m.atOnce,
				m.atOnce ? "a piece handed over once made is known for one" : "a piece handed over as it was made is known for one", m.voice);

		// Nothing is to be told from too little audio, nor from a clock that never started or went backwards.
		Check(!HandedInOneGo(500, 500, 0.9 * second, second), "a piece with less than a second of audio tells nothing");
		Check(!HandedInOneGo(0, 500, five, second) && !HandedInOneGo(900, 800, five, second), "nor a piece whose clock never started or went backwards");
		Check(HandedInOneGo(50, 50, second, second), "a second of audio handed over at once is one handed over at once");
		Check(!HandedInOneGo(100, 1100, second, second), "a second of audio handed over as it was made is not");
	}

	// What becomes of a word event whose place runs past the text. The places
	// are as the runtime reported them, through its 1.22.1 and 1.22.2, read as
	// characters: it counts them in UTF-8 bytes, so in a language with many
	// accented letters they run on.
	void TestKeepWithinText()
	{
		using SynthesisPipeline::KeepWithinText;

		const std::wstring viet = L"Xin ch\u00E0o, t\u00F4i r\u1EA5t vui \u0111\u01B0\u1EE3c g\u1EB7p b\u1EA1n.";
		Check(viet.size() == 35,
			"the Vietnamese sentence is 35 characters; the runtime reports its last two words at 35 and 41, in bytes");

		size_t at = 35, n = 5;
		Check(!KeepWithinText(at, n, viet.size()),
			"an event placed at the end of the text, \"g\u1EB7p\" of the Vietnamese sentence, is dropped");
		at = 41; n = 6;
		Check(!KeepWithinText(at, n, viet.size()), "and one past the end, \"b\u1EA1n.\"");
		at = 33; n = 6;
		Check(KeepWithinText(at, n, viet.size()) && n == 2, "an event that runs past the end is cut back to it");
		at = 10; n = 3;
		Check(KeepWithinText(at, n, viet.size()) && at == 10 && n == 3, "one well inside is as it was");
		at = 5; n = 1;
		Check(!KeepWithinText(at, n, 5), "one that begins at the end of a text is dropped");
		at = 4; n = 0;
		Check(!KeepWithinText(at, n, 5), "and one of no length, the kind that has crashed .NET hosts");
		at = 0; n = 5;
		Check(KeepWithinText(at, n, 5), "a whole text is an event");
	}
	SPEVENT WordEvent(ULONG offset)
	{
		SPEVENT ev{};
		ev.eEventId = SPEI_WORD_BOUNDARY;
		ev.elParamType = SPET_LPARAM_IS_UNDEFINED;
		ev.lParam = offset;
		ev.wParam = 3;
		return ev;
	}

	std::string Describe(const std::vector<SynthesisPipeline::QueueItem>& items)
	{
		std::string out;
		for (const auto& item : items)
		{
			out += item.events.empty() ? "" : "[" + std::to_string(item.events.size()) + " events at "
				+ std::to_string(item.events.front().ullAudioStreamOffset) + "] ";
			out += item.audio.empty() ? "" : "<" + std::to_string(item.audio.size()) + " bytes> ";
		}
		return out;
	}

	void TestAssembler()
	{
		using SynthesisPipeline::PieceAssembler;
		const double bps = 48000;
		std::vector<uint8_t> chunk(48000, 1);

		{
			// An estimated word handed over before its audio: it goes at the
			// audio handed over so far, whatever time was estimated for it.
			PieceAssembler piece;
			piece.AddEvent(WordEvent(0), 7.5f, true);
			piece.AddAudio(chunk.data(), chunk.size());
			const auto items = piece.Release(1000, bps, true);
			Check(items.size() == 1 && items[0].events.size() == 1 && items[0].events[0].ullAudioStreamOffset == 1000
				&& items[0].audio.size() == 48000, "an estimated word comes before the audio handed over after it", Describe(items));
		}
		{
			// An estimated word that came with the end of the audio, with a
			// time that lies within it: the audio up to that time, then the
			// word with the rest.
			PieceAssembler piece;
			piece.AddAudio(chunk.data(), chunk.size());
			piece.AddEvent(WordEvent(0), 0.5f, true);
			const auto items = piece.Release(0, bps, true);
			Check(items.size() == 2 && items[0].events.empty() && items[0].audio.size() == 24000
				&& items[1].events.size() == 1 && items[1].events[0].ullAudioStreamOffset == 24000
				&& items[1].audio.size() == 24000,
				"an estimated word timed inside the audio goes at its time, after the audio before it", Describe(items));
		}
		{
			// The same, with a time past the end of the audio: at the end.
			PieceAssembler piece;
			piece.AddAudio(chunk.data(), chunk.size());
			piece.AddEvent(WordEvent(0), 60.0f, true);
			const auto items = piece.Release(0, bps, true);
			Check(items.size() == 2 && items[0].events.empty() && items[0].audio.size() == 48000
				&& items[1].events.size() == 1 && items[1].events[0].ullAudioStreamOffset == 48000 && items[1].audio.empty(),
				"a word timed past the audio goes after all of it", Describe(items));
		}
		{
			// A measured word goes at its time, and is held until the audio
			// reaches it.
			PieceAssembler piece;
			piece.AddEvent(WordEvent(0), 1.0f, false);
			piece.AddAudio(chunk.data(), chunk.size());
			const auto early = piece.Release(0, bps, false, 24000);
			Check(early.size() == 1 && early[0].events.empty() && early[0].audio.size() == 24000,
				"a measured word is not released before the audio that reaches it", Describe(early));
			const auto then = piece.Release(24000, bps, false, 48000);
			Check(then.size() == 2 && then[0].events.empty() && then[0].audio.size() == 24000
				&& then[1].events.size() == 1 && then[1].events[0].ullAudioStreamOffset == 48000 && then[1].audio.empty(),
				"and is released once the audio has reached it", Describe(then));
			piece.AddAudio(chunk.data(), chunk.size());
			const auto rest = piece.Release(48000, bps, true);
			Check(rest.size() == 1 && rest[0].events.empty() && rest[0].audio.size() == 48000, "then the rest of the audio", Describe(rest));
		}
		{
			// Words at one position go together, in the order they came; one
			// that comes with the end of the audio, timed inside it, goes at
			// its time.
			PieceAssembler piece;
			piece.AddEvent(WordEvent(0), 0.0f, true);
			piece.AddEvent(WordEvent(5), 0.0f, true);
			piece.AddAudio(chunk.data(), chunk.size());
			piece.AddEvent(WordEvent(9), 0.75f, true);
			const auto items = piece.Release(0, bps, true);
			Check(items.size() == 2 && items[0].events.size() == 2 && items[0].events[0].lParam == 0
				&& items[0].events[1].lParam == 5 && items[0].audio.size() == 36000
				&& items[1].events.size() == 1 && items[1].events[0].lParam == 9 && items[1].events[0].ullAudioStreamOffset == 36000
				&& items[1].audio.size() == 12000,
				"words at one position are added together, in the order they came", Describe(items));
		}
		{
			// A word that arrives after its audio has gone out is not lost: it
			// goes out at once, after what is already out.
			PieceAssembler piece;
			piece.AddAudio(chunk.data(), chunk.size());
			const auto first = piece.Release(0, bps, false, 48000);
			Check(first.size() == 1 && first[0].audio.size() == 48000, "audio released in part", Describe(first));
			piece.AddEvent(WordEvent(0), 0.25f, true);
			const auto rest = piece.Release(48000, bps, true);
			Check(rest.size() == 1 && rest[0].events.size() == 1 && rest[0].events[0].ullAudioStreamOffset == 48000,
				"a late word still goes to SAPI, after the audio that is out", Describe(rest));
		}
		{
			// A piece that streams out in parts, words arriving between the
			// parts: each word goes at the audio handed over when it arrived,
			// counted once, wherever the earlier parts had got to.
			PieceAssembler piece;
			piece.AddAudio(chunk.data(), chunk.size());
			const auto part1 = piece.Release(0, bps, false, 48000);
			piece.AddEvent(WordEvent(10), 30.0f, true);                 // arrived after 48000 bytes
			piece.AddAudio(chunk.data(), chunk.size());
			const auto part2 = piece.Release(48000, bps, false, 96000);
			Check(part1.size() == 1 && part1[0].audio.size() == 48000 && part2.size() == 1
				&& part2[0].events.size() == 1 && part2[0].events[0].ullAudioStreamOffset == 48000 && part2[0].audio.size() == 48000,
				"a word that arrived after the first part goes before the second", Describe(part1) + "| " + Describe(part2));
			piece.AddEvent(WordEvent(20), 30.0f, true);                 // arrived after 96000 bytes
			piece.AddEvent(WordEvent(30), 30.0f, true);                 // and another, straight after
			piece.AddAudio(chunk.data(), chunk.size());
			const auto part3 = piece.Release(96000, bps, true);
			Check(part3.size() == 1 && part3[0].events.size() == 2 && part3[0].events[0].ullAudioStreamOffset == 96000
				&& part3[0].events[1].ullAudioStreamOffset == 96000 && part3[0].audio.size() == 48000,
				"words that arrived after the second part go before the third", Describe(part3));
		}
		{
			// Offsets count from the start of the utterance, not of the piece.
			PieceAssembler piece;
			piece.AddAudio(chunk.data(), chunk.size());
			const auto items = piece.Release(96000, bps, true);
			Check(items.size() == 1 && items[0].audio.size() == 48000, "audio of a later piece", Describe(items));
			PieceAssembler next;
			next.AddEvent(WordEvent(0), 0.0f, true);
			next.AddAudio(chunk.data(), chunk.size());
			const auto withWord = next.Release(144000, bps, true);
			Check(withWord.size() == 1 && withWord[0].events.size() == 1 && withWord[0].events[0].ullAudioStreamOffset == 144000,
				"the word's place counts the audio of the whole utterance", Describe(withWord));
		}
		{
			// Nothing to say: nothing to release.
			PieceAssembler piece;
			Check(piece.Release(0, bps, true).empty(), "an empty piece releases nothing");
			Check(piece.Bytes() == 0 && piece.HeldBytes() == 0, "and holds nothing");
		}
		{
			// A voice that hands its word events over only once a sentence's
			// audio is complete is told apart from one in step: the events
			// that came after all the audio are counted, and only those.
			PieceAssembler late;
			late.AddAudio(chunk.data(), chunk.size());
			for (int i = 0; i < 3; ++i) late.AddEvent(WordEvent(0), 0.5f * i, true);
			const auto items = late.Release(0, bps, true);
			Check(items.size() == 3 && items[0].events.size() == 1 && items[0].audio.size() == 24000
				&& items[1].events.size() == 1 && items[1].audio.size() == 24000
				&& items[2].events.size() == 1 && items[2].audio.empty()
				&& late.LateEvents() == 3 && late.Events() == 3, "three events after all the audio: three late, of three, placed by the times they report", Describe(items));
			PieceAssembler inStep;
			inStep.AddEvent(WordEvent(0), 0.0f, true);
			inStep.AddAudio(chunk.data(), chunk.size());
			inStep.AddEvent(WordEvent(5), 1.0f, true);
			const auto ok = inStep.Release(0, bps, true);
			Check(ok.size() == 2 && ok[0].events.size() == 1 && ok[0].audio.size() == 48000 && ok[1].events.size() == 1
				&& inStep.LateEvents() == 1 && inStep.Events() == 2, "one before its audio and one after all of it: one late, of two", Describe(ok));
			PieceAssembler measured;
			measured.AddAudio(chunk.data(), chunk.size());
			measured.AddEvent(WordEvent(0), 0.5f, false);
			measured.Release(0, bps, true);
			Check(measured.LateEvents() == 0, "a provider's measured time is never taken for late");
			// A finished piece holds nothing. (Its counters of events stay
			// readable for the caller; nothing of its audio does.)
			Check(late.HeldBytes() == 0 && late.Bytes() == 0 && inStep.HeldBytes() == 0 && inStep.Bytes() == 0,
				"a finished piece holds no audio: not a byte, and no underflow either");
		}
	}

	void TestQueue()
	{
		using SynthesisPipeline::Queue;
		using SynthesisPipeline::QueueItem;
		std::atomic_bool cancelled{ false };

		Queue q;
		QueueItem out;
		Check(q.WaitAndPop(out, 0) == Queue::Pop::Timeout, "an open queue with nothing in it times out");
		QueueItem full; full.audio.assign(150, 0);
		Check(q.Push(std::move(full), 150, cancelled), "the first item goes in");
		Check(q.WaitForAudio(150, 0) == Queue::Wait::Ready && q.WaitForAudio(151, 0) == Queue::Wait::Timeout, "the queue knows how much audio it holds");

		QueueItem next; next.audio.assign(100, 0);
		std::thread waits([&] { Check(q.Push(std::move(next), 150, cancelled), "a push waits for room, then goes in"); });
		std::this_thread::sleep_for(std::chrono::milliseconds(80));
		Check(q.WaitAndPop(out, 0) == Queue::Pop::Item && out.audio.size() == 150, "taking the item makes room");
		waits.join();
		Check(q.WaitAndPop(out, 0) == Queue::Pop::Item && out.audio.size() == 100, "the push that waited went in");

		QueueItem fill; fill.audio.assign(150, 0);
		q.Push(std::move(fill), 150, cancelled);
		QueueItem refusedItem; refusedItem.audio.assign(100, 0);
		std::thread refused([&] { Check(!q.Push(std::move(refusedItem), 150, cancelled), "a push that was cancelled is refused"); });
		std::this_thread::sleep_for(std::chrono::milliseconds(80));
		cancelled = true;
		q.Wake();
		refused.join();

		Queue r;
		std::atomic_bool notCancelled{ false };
		QueueItem c; c.audio.assign(100, 0);
		QueueItem d; d.audio.assign(100, 0);
		r.Push(std::move(c), 150, notCancelled);
		r.Push(std::move(d), 150, notCancelled);
		r.Close();
		// Closed with its last item still waiting: nothing more can come, so
		// waiting for more audio ends — an utterance shorter than the cushion.
		Check(r.WaitForAudio(100000, 10) == Queue::Wait::Closed, "waiting for audio ends once the worker is done, its last item still queued");
		Check(r.WaitAndPop(out, 1000) == Queue::Pop::Item && out.audio.size() == 100, "what was queued still comes out after closing");
		Check(r.WaitAndPop(out, 1000) == Queue::Pop::Item && out.audio.size() == 100, "and the rest of it");
		Check(r.WaitAndPop(out, 1000) == Queue::Pop::Closed, "then the queue says it is closed");
		Check(r.WaitForAudio(1, 10) == Queue::Wait::Closed, "and so does waiting for audio");
		r.Clear();
		Check(r.WaitAndPop(out, 0) == Queue::Pop::Timeout, "a cleared queue is open and empty again");
	}
	// SAPI's rate and pitch, as the runtime is asked for them.
	void TestProsody()
	{
		using SynthesisPipeline::kMaxRuntimeSpeed;
		using SynthesisPipeline::kMinRuntimeSpeed;
		using SynthesisPipeline::PitchFactorFor;
		using SynthesisPipeline::PieceEndWithProsody;
		using SynthesisPipeline::Prosody;
		using SynthesisPipeline::ProsodyAt;
		using SynthesisPipeline::ProsodyChange;
		using SynthesisPipeline::RuntimeRate;
		using SynthesisPipeline::SpeedForRate;

		const auto about = [](float a, float b) { return std::fabs(a - b) <= 0.01f * (std::max)(1.0f, b); };

		Check(about(SpeedForRate(0), 1.0f), "no change of rate is the voice's own speed");
		Check(about(SpeedForRate(10), 3.0f) && about(SpeedForRate(-10), 1.0f / 3.0f), "ten steps up are three times as fast, and ten down a third");
		Check(about(SpeedForRate(5) * SpeedForRate(-5), 1.0f), "five steps up and five steps down undo one another");
		Check(SpeedForRate(15) == SpeedForRate(10) && SpeedForRate(-15) == SpeedForRate(-10), "a rate past ten steps is held at ten");
		Check(SpeedForRate(3) > SpeedForRate(2) && SpeedForRate(-2) > SpeedForRate(-3), "each step up is faster than the one before");

		Check(about(PitchFactorFor(0), 1.0f) && about(PitchFactorFor(10), 1.5f) && about(PitchFactorFor(-10), 0.5f), "pitch is five per cent to a step");
		Check(PitchFactorFor(12) == PitchFactorFor(10) && PitchFactorFor(-12) == PitchFactorFor(-10), "pitch past ten steps is held at ten");

		Check(RuntimeRate(Prosody{ 10, 10 }, false) == SpeedForRate(10), "where the runtime is taken at its word, the rate is the speed alone, pitch and all");
		Check(RuntimeRate(Prosody{}, true) == 1.0f, "nothing asked is the voice's own speed, made up for or not");

		// What the Piper family's runtime does with a speed, as it was measured
		// (kRuntimeSpeedExponent says when this, with the fit, can go):
		// the time a sentence takes follows it as speed^-0.64. The pitch
		// shift keeps the length of the speech, so pitch asks nothing of it.
		// Asked with the rate, that comes to the time the rate stands for —
		// within the bounds a model is made for.
		const auto takes = [](const Prosody& p) {
			return std::pow(RuntimeRate(p, true), -0.64f);
		};
		const Prosody within[] = {
			{ -5, 0 }, { -2, 0 }, { 0, 0 }, { 3, 0 }, { 5, 0 },
			{ -3, 10 }, { 0, 10 }, { 3, 10 }, { 5, 10 },
			{ -5, -10 }, { -3, -10 }, { 0, -10 } };
		for (const Prosody& p : within) {
			const double target = 1.0 / SpeedForRate(p.rate);
			Check(std::fabs(takes(p) - target) <= 0.10 * target,
				("the Piper family comes to the time the rate stands for: rate " + std::to_string(p.rate) + ", pitch " + std::to_string(p.pitch)).c_str());
		}
		Check(RuntimeRate(Prosody{ 10, 0 }, true) == kMaxRuntimeSpeed && RuntimeRate(Prosody{ -10, 0 }, true) == kMinRuntimeSpeed,
			"a speed the model is not made for is held at the bounds: rate +10 and -10");
		Check(RuntimeRate(Prosody{ 0, 10 }, true) == RuntimeRate(Prosody{ 0, 0 }, true) && RuntimeRate(Prosody{ 0, -10 }, true) == RuntimeRate(Prosody{ 0, 0 }, true),
			"pitch asks nothing of the speed: the runtime's pitch shift keeps the length of the speech");
		Check(RuntimeRate(Prosody{ 5, 10 }, true) == RuntimeRate(Prosody{ 5, 0 }, true), "and rate with pitch changes the speed only by the rate");

		const std::vector<ProsodyChange> none;
		Check(ProsodyAt(none, 0) == Prosody{}, "with no change, the voice's own settings");
		const std::vector<ProsodyChange> changes{ { 0, Prosody{ 5, 0 } }, { 40, Prosody{ 5, 4 } }, { 90, Prosody{ -3, 4 } } };
		Check(ProsodyAt(changes, 0).rate == 5 && ProsodyAt(changes, 39).pitch == 0 && ProsodyAt(changes, 40).pitch == 4 && ProsodyAt(changes, 400).rate == -3,
			"the settings in force are those of the last change at or before");

		Check(PieceEndWithProsody(100, changes, 50) == 90 && PieceEndWithProsody(100, changes, 95) == 100,
			"a piece runs to its end unless the settings change inside it");
		Check(PieceEndWithProsody(100, changes, 40) == 90 && PieceEndWithProsody(100, changes, 90) == 100,
			"a change where the piece begins is in force from its start, and is not an end");
		Check(PieceEndWithProsody(30, changes, 0) == 30 && PieceEndWithProsody(40, changes, 0) == 40, "a change at or past the end is the next piece's");
	}
}

int main()
{
	TestSentenceEnds();
	TestPieces();
	TestFirstPiece();
	TestHandedInOneGo();
	TestKeepWithinText();
	TestProsody();
	TestAssembler();
	TestQueue();
	std::printf("%s: %d failure(s)\n", g_failures == 0 ? "PASS" : "FAIL", g_failures);
	return g_failures;
}