import { Anchor, Card, List, Paper, Typography } from '@mantine/core';
import Markdown from 'react-markdown';
import remarkGfm from 'remark-gfm';
import { Link, useParams } from 'react-router-dom';
import { ScreenHeader } from '../components/ScreenHeader';

// Hướng dẫn sử dụng: mỗi file docs/*.md là một trang. Tiêu đề lấy từ dòng "# ..." đầu file.
const files = import.meta.glob('../../../docs/huong-dan/*.md', { query: '?raw', import: 'default', eager: true }) as Record<string, string>;
const pages = Object.entries(files).map(([path, body]) => ({
  slug: path.split('/').pop()!.replace(/\.md$/, ''),
  title: /^#\s+(.+)$/m.exec(body)?.[1] ?? path,
  body,
})).sort((a, b) => a.slug.localeCompare(b.slug));

export function HelpPage() {
  const { slug } = useParams();
  const page = pages.find((p) => p.slug === slug);
  if (!page) {
    return (
      <>
        <ScreenHeader title="Hướng dẫn sử dụng" screenId="help" />
        <Card withBorder>
          <List spacing="xs">
            {pages.map((p) => <List.Item key={p.slug}><Anchor component={Link} to={`/huong-dan/${p.slug}`}>{p.title}</Anchor></List.Item>)}
          </List>
        </Card>
      </>
    );
  }
  return (
    <>
      <Anchor component={Link} to="/huong-dan" size="sm">← Tất cả hướng dẫn</Anchor>
      <Paper withBorder p="lg" mt="sm">
        <Typography><Markdown remarkPlugins={[remarkGfm]}>{page.body}</Markdown></Typography>
      </Paper>
    </>
  );
}
