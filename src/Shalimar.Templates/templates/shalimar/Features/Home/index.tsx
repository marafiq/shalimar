import type { ComponentProps } from '@generated/shalimar-types.g'

type HomeProps = ComponentProps['homeProps']

export default function Home({ message }: HomeProps) {
    return (
        <div>
            <h1>{message}</h1>
            <p>Edit Features/Home/index.tsx to get started.</p>
        </div>
    )
}
