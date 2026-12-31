// Copyright (c) 2026 CroketWorld. Licensed under the MS-PL.
// User-mode tests of the cable buffer. No framework: exits with 1 if anything fails.

#include "../src/cablebuffer.h"
#include <cstdint>
#include <cstdio>
#include <cstring>
#include <random>
#include <vector>

namespace
{
constexpr unsigned Frame = 4;
constexpr unsigned Ms = 192;            // Bytes per millisecond at 48 kHz, 16 bits, stereo.
constexpr unsigned Capacity = 500 * Ms;
constexpr unsigned Latency = 20 * Ms;

int g_failures = 0;
int g_checks = 0;

void Check(bool ok, const char *what, int line)
{
    ++g_checks;
    if (!ok)
    {
        ++g_failures;
        std::printf("FALLO linea %d: %s\n", line, what);
    }
}
#define CHECK(x) Check((x), #x, __LINE__)

// A cable with guard bytes around its storage.
struct Cable
{
    std::vector<unsigned char> memory;
    CableBuffer buffer{};
    uint32_t nextFrame = 1;             // Frames are numbered from 1; 0 is silence.

    explicit Cable(unsigned capacity = Capacity, unsigned latency = Latency) : memory(capacity + 32, 0xCD)
    {
        buffer.Initialize(memory.data() + 16, capacity, Frame, latency);
    }

    void Write(unsigned bytes)
    {
        std::vector<uint32_t> frames(bytes / Frame);
        for (auto &f : frames) { f = nextFrame++; }
        buffer.Write(frames.data(), bytes);
    }

    std::vector<uint32_t> Read(unsigned bytes, unsigned *real = nullptr)
    {
        std::vector<uint32_t> frames(bytes / Frame, 0xEEEEEEEE);
        unsigned got = buffer.Read(frames.data(), bytes);
        if (real) { *real = got; }
        return frames;
    }

    bool GuardsIntact() const
    {
        for (int i = 0; i < 16; ++i)
        {
            if (memory[i] != 0xCD || memory[memory.size() - 1 - i] != 0xCD) { return false; }
        }
        return true;
    }
};

bool AllSilence(const std::vector<uint32_t> &v)
{
    for (auto f : v) { if (f != 0) { return false; } }
    return true;
}

void SilenceWithoutWriter()
{
    Cable c;
    c.buffer.ReaderStart();
    unsigned real = 1;
    CHECK(AllSilence(c.Read(10 * Ms, &real)));
    CHECK(real == 0);
}

void NothingIsKeptWithoutReader()
{
    Cable c;
    c.buffer.WriterStart();
    c.Write(100 * Ms);
    CHECK(c.buffer.Available() == 0);
    c.buffer.ReaderStart();
    CHECK(AllSilence(c.Read(10 * Ms)));
}

void ReopeningTheMicrophoneDropsOldAudio()
{
    Cable c;
    c.buffer.ReaderStart();
    c.buffer.WriterStart();
    c.Write(100 * Ms);
    c.buffer.ReaderStop();
    c.buffer.ReaderStart();
    CHECK(c.buffer.Available() == 0);
    CHECK(AllSilence(c.Read(10 * Ms)));
}

void WaitsForTheReserveAndThenIsExact()
{
    Cable c;
    c.buffer.ReaderStart();
    c.buffer.WriterStart();
    uint32_t expected = 0;
    bool started = false;
    unsigned silentReads = 0;
    for (int i = 0; i < 1000; ++i)
    {
        c.Write(10 * Ms);
        for (auto f : c.Read(10 * Ms))
        {
            if (!started && f == 0) { continue; }
            if (!started) { started = true; CHECK(f == 1); expected = f; }
            if (f != expected) { CHECK(!"muestra perdida o repetida"); return; }
            ++expected;
        }
        if (!started) { ++silentReads; }
    }
    CHECK(started);
    CHECK(silentReads == 2);            // 10 ms asked + 20 ms of reserve.
}

// Steps of different size and with jitter: once started there must be no gaps.
void NoGapsWithJitter(unsigned writeMs, unsigned readMs, unsigned jitterMs, unsigned seed)
{
    Cable c;
    std::mt19937 rng(seed);
    std::uniform_int_distribution<int> jitter(0, static_cast<int>(jitterMs));
    c.buffer.ReaderStart();
    c.buffer.WriterStart();

    // Each end transfers exactly the time elapsed since its previous turn, as the driver does.
    unsigned lastWrite = 0, lastRead = 0, nextWrite = writeMs, nextRead = readMs;
    uint32_t expected = 0;
    unsigned worst = 0;
    for (unsigned now = 1; now < 60000; ++now)
    {
        if (now >= nextWrite)
        {
            c.Write((now - lastWrite) * Ms);
            lastWrite = now;
            nextWrite += writeMs;
            nextWrite = (nextWrite > now ? nextWrite : now + 1) + 0;
            if (jitterMs) { nextWrite = lastWrite + writeMs + jitter(rng) - jitterMs / 2; }
        }
        if (now >= nextRead)
        {
            for (auto f : c.Read((now - lastRead) * Ms))
            {
                if (expected == 0 && f == 0) { continue; }
                if (expected == 0) { expected = f; }
                if (f != expected)
                {
                    std::printf("escritura %u ms, lectura %u ms, variacion %u ms, instante %u\n", writeMs, readMs, jitterMs, now);
                    CHECK(!"corte");
                    return;
                }
                ++expected;
            }
            lastRead = now;
            nextRead = now + readMs + (jitterMs ? jitter(rng) - jitterMs / 2 : 0);
        }
        worst = c.buffer.Available() > worst ? c.buffer.Available() : worst;
    }
    CHECK(expected > 0);
    CHECK(worst <= Capacity);
    CHECK(c.GuardsIntact());
}

void TheEndOfASoundIsDelivered()
{
    Cable c;
    c.buffer.ReaderStart();
    c.buffer.WriterStart();
    c.Write(5 * Ms);                    // Shorter than the reserve.
    c.buffer.WriterStop();
    unsigned real = 0;
    auto v = c.Read(10 * Ms, &real);
    CHECK(real == 5 * Ms);
    CHECK(v[0] == 1 && v[5 * 48 - 1] == 5 * 48 && v[5 * 48] == 0);
    CHECK(AllSilence(c.Read(10 * Ms)));
}

void PlayingAgainRecoversTheReserve()
{
    Cable c;
    c.buffer.ReaderStart();
    c.buffer.WriterStart();
    c.Write(40 * Ms);
    c.buffer.WriterStop();
    c.Read(100 * Ms);
    c.buffer.WriterStart();
    c.Write(10 * Ms);
    unsigned real = 1;
    c.Read(10 * Ms, &real);
    CHECK(real == 0);
    c.Write(20 * Ms);
    c.Read(10 * Ms, &real);
    CHECK(real == 10 * Ms);
}

void OverflowKeepsTheNewest()
{
    Cable c(100 * Ms, 0);
    c.buffer.ReaderStart();
    c.buffer.WriterStart();
    c.Write(70 * Ms);
    c.Write(70 * Ms);
    CHECK(c.buffer.Available() == 100 * Ms);
    c.buffer.WriterStop();
    auto v = c.Read(100 * Ms);
    CHECK(v.front() == 40 * 48 + 1 && v.back() == 140 * 48);

    c.buffer.WriterStart();
    c.Write(250 * Ms);                  // A single write larger than the buffer.
    c.buffer.WriterStop();
    v = c.Read(100 * Ms);
    CHECK(v.back() == 390 * 48 && v.front() == 290 * 48 + 1);
    CHECK(c.GuardsIntact());
}

void DelayIsBounded()
{
    Cable c;
    c.buffer.ReaderStart();
    c.buffer.WriterStart();
    for (int i = 0; i < 10; ++i) { c.Write(10 * Ms); c.Read(10 * Ms); }
    for (int i = 0; i < 40; ++i) { c.Write(10 * Ms); }      // The reader is held up for 400 ms.
    c.Read(10 * Ms);
    CHECK(c.buffer.Available() <= 60 * Ms);
}

void NullSourceIsSilence()
{
    Cable c;
    c.buffer.ReaderStart();
    c.buffer.WriterStart();
    c.Write(10 * Ms);
    c.buffer.Write(nullptr, 40 * Ms);
    c.buffer.WriterStop();
    unsigned real = 0;
    auto v = c.Read(20 * Ms, &real);
    CHECK(real == 20 * Ms);
    CHECK(v[10 * 48 - 1] == 10 * 48 && v[10 * 48] == 0 && v.back() == 0);
}

void PartialFramesDoNotSwapChannels()
{
    Cable c(100 * Ms, 0);
    c.buffer.ReaderStart();
    c.buffer.WriterStart();
    uint32_t frames[4] = { 1, 2, 3, 4 };
    c.buffer.Write(frames, 7);          // One whole frame.
    CHECK(c.buffer.Available() == 4);
    c.buffer.Write(frames + 1, 4);
    c.buffer.WriterStop();
    unsigned char out[11];
    std::memset(out, 0xEE, sizeof(out));
    CHECK(c.buffer.Read(out, sizeof(out)) == 8);
    uint32_t v[2];
    std::memcpy(v, out, 8);
    CHECK(v[0] == 1 && v[1] == 2 && out[8] == 0 && out[9] == 0 && out[10] == 0);
    c.buffer.Write(frames, 0);
    CHECK(c.buffer.Read(out, 0) == 0);
}

// Any sequence of calls: never outside its memory, never out of order.
void RandomSequences()
{
    std::mt19937 rng(20260101);
    for (int round = 0; round < 300; ++round)
    {
        Cable c((1 + rng() % 200) * Frame, (rng() % 50) * Frame);
        uint32_t last = 0;
        for (int step = 0; step < 500; ++step)
        {
            switch (rng() % 12)
            {
            case 0: c.buffer.WriterStart(); break;
            case 1: c.buffer.WriterStop(); break;
            case 2: c.buffer.ReaderStart(); break;
            case 3: c.buffer.ReaderStop(); break;
            case 4: case 5: case 6: case 7: c.Write((rng() % 300) * Frame); break;
            default:
                for (auto f : c.Read((rng() % 300) * Frame))
                {
                    if (f == 0) { continue; }
                    if (f <= last || f >= c.nextFrame) { std::printf("ronda %d paso %d: %u tras %u, siguiente %u\n", round, step, f, last, c.nextFrame); CHECK(!"fuera de orden"); return; }
                    last = f;
                }
            }
        }
        if (!c.GuardsIntact()) { CHECK(!"fuera de su memoria"); return; }
    }
    CHECK(true);
}
}

int main()
{
    SilenceWithoutWriter();
    NothingIsKeptWithoutReader();
    ReopeningTheMicrophoneDropsOldAudio();
    WaitsForTheReserveAndThenIsExact();
    for (unsigned seed = 1; seed <= 10; ++seed)
    {
        NoGapsWithJitter(10, 10, 0, seed);
        NoGapsWithJitter(10, 10, 6, seed);
        NoGapsWithJitter(3, 10, 2, seed);
        NoGapsWithJitter(10, 3, 2, seed);
        NoGapsWithJitter(50, 10, 6, seed);
        NoGapsWithJitter(10, 50, 6, seed);
        NoGapsWithJitter(100, 10, 6, seed);
    }
    TheEndOfASoundIsDelivered();
    PlayingAgainRecoversTheReserve();
    OverflowKeepsTheNewest();
    DelayIsBounded();
    NullSourceIsSilence();
    PartialFramesDoNotSwapChannels();
    RandomSequences();

    std::printf("%d comprobaciones, %d fallos\n", g_checks, g_failures);
    return g_failures ? 1 : 0;
}
